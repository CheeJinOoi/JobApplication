using Demo.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Linq;
using System.Threading.Tasks;

namespace Demo.Controllers
{
    public class JobsController : Controller
    {
        private readonly DB db;
        public JobsController(DB db) { this.db = db; }

        // Public search page
        [AllowAnonymous]
        public IActionResult Search(JobSearchVM vm)
        {
            var q = db.Jobs.AsQueryable();

            if (!string.IsNullOrWhiteSpace(vm.Keyword))
                q = q.Where(j => j.Title.Contains(vm.Keyword) || j.Description.Contains(vm.Keyword));
            if (!string.IsNullOrWhiteSpace(vm.Location))
                q = q.Where(j => j.Location != null && j.Location.Contains(vm.Location));
            if (!string.IsNullOrWhiteSpace(vm.Type))
                q = q.Where(j => j.Type == vm.Type);
            if (!string.IsNullOrWhiteSpace(vm.Skills))
                q = q.Where(j => j.Skills != null && j.Skills.Contains(vm.Skills));
            if (vm.MinSalary.HasValue)
                q = q.Where(j => j.Salary >= vm.MinSalary.Value);
            if (vm.MaxSalary.HasValue)
                q = q.Where(j => j.Salary <= vm.MaxSalary.Value);

            q = q.Where(j => j.Status == "active");

            var list = q.OrderBy(j => j.Title).ToList();
            return View(list);
        }

        // Job details page
        [AllowAnonymous]
        public IActionResult Detail(string id)
        {
            var job = db.Jobs.Include(j => j.Employer).FirstOrDefault(j => j.Id == id);
            if (job == null) return RedirectToAction("Search");
            var company = db.CompanyProfiles.Find(job.EmployerEmail);
            ViewBag.Company = company;
            // Build gallery: job image, company logo, and company uploaded photos
            var gallery = new List<string>();
            if (!string.IsNullOrEmpty(job.ImageURL)) gallery.Add(Url.Content($"~/jobs/{job.ImageURL}"));
            if (!string.IsNullOrEmpty(company?.LogoUrl)) gallery.Add(company!.LogoUrl);
            // Company gallery folder: /images/company/{emailSanitized}
            var emailSan = (job.EmployerEmail ?? string.Empty).Replace("@","_");
            var dir = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "images", "company", emailSan);
            if (Directory.Exists(dir))
            {
                foreach (var f in Directory.EnumerateFiles(dir))
                {
                    var rel = Url.Content($"~/images/company/{emailSan}/{Path.GetFileName(f)}");
                    gallery.Add(rel);
                }
            }
            ViewBag.Gallery = gallery;
            
            // Check if the current user has already applied for this job
            if (User.Identity!.IsAuthenticated && User.IsInRole("JobSeeker"))
            {
                var userEmail = User.Identity.Name!;
                ViewBag.HasApplied = db.Applications.Any(a => a.JobId == id && a.JobSeekerEmail == userEmail);
            }
            
            return View(job);
        }

        // JobSeeker apply
        [Authorize(Roles = "JobSeeker")]
        [HttpPost]
        public async Task<IActionResult> Apply(string id)
        {
            var job = db.Jobs.Find(id);
            if (job == null || job.Status != "active") return RedirectToAction("Detail", new { id });
            var me = User.Identity!.Name!;
            // Prevent duplicate application
            if (!db.Applications.Any(a => a.JobId == id && a.JobSeekerEmail == me))
            {
                db.Applications.Add(new Application
                {
                    JobId = id,
                    JobSeekerEmail = me,
                    Status = "Applied"
                });
                db.SaveChanges();
                TempData["Info"] = "You have successfully applied for the job";

                // Email notify employer (best-effort)
                try
                {
                    var emp = db.Employers.FirstOrDefault(e => e.Email == job.EmployerEmail);
                    if (emp != null)
                    {
                        var mail = new System.Net.Mail.MailMessage();
                        mail.To.Add(new System.Net.Mail.MailAddress(emp.Email, emp.Name));
                        mail.Subject = $"New application for {job.Title} ({job.Id})";
                        mail.Body = $"JobSeeker {me} has applied to your job {job.Title}.";
                        new Helper(HttpContext.RequestServices.GetRequiredService<IWebHostEnvironment>(),
                                   HttpContext.RequestServices.GetRequiredService<IHttpContextAccessor>(),
                                   HttpContext.RequestServices.GetRequiredService<IConfiguration>())
                                   .SendEmail(mail);
                    }
                }
                catch { /* ignore email errors to not block flow */ }

                // Email notify jobseeker (best-effort)
                try
                {
                    var member = db.Members.FirstOrDefault(m => m.Email == me);
                    if (member != null)
                    {
                        var mail = new System.Net.Mail.MailMessage();
                        mail.To.Add(new System.Net.Mail.MailAddress(member.Email, member.Name));
                        mail.Subject = $"Application submitted: {job.Title} ({job.Id})";
                        mail.Body = $"You have successfully applied to {job.Title}.";
                        new Helper(HttpContext.RequestServices.GetRequiredService<IWebHostEnvironment>(),
                                   HttpContext.RequestServices.GetRequiredService<IHttpContextAccessor>(),
                                   HttpContext.RequestServices.GetRequiredService<IConfiguration>())
                                   .SendEmail(mail);
                    }
                }
                catch { /* ignore email errors */ }

                // SMS notify jobseeker (best-effort)
                try
                {
                    var member = db.Members.FirstOrDefault(m => m.Email == me);
                    var phone = member?.PhoneNumber;
                    if (!string.IsNullOrWhiteSpace(phone))
                    {
                        await HttpContext.RequestServices.GetRequiredService<Demo.Services.SmsService>()
                            .SendSmsAsync(phone, $"Your application to {job.Title} has been submitted.");
                    }
                }
                catch { /* ignore SMS errors */ }

                // SMS notify employer (best-effort)
                try
                {
                    var emp = db.Employers.FirstOrDefault(e => e.Email == job.EmployerEmail);
                    var phone = emp?.PhoneNumber;
                    if (!string.IsNullOrWhiteSpace(phone))
                    {
                        await HttpContext.RequestServices.GetRequiredService<Demo.Services.SmsService>()
                            .SendSmsAsync(phone, $"New application received for {job.Title}.");
                    }
                }
                catch { /* ignore SMS errors */ }
            }
            return RedirectToAction("MyApplications");
        }

        // JobSeeker applications history
        [Authorize(Roles = "JobSeeker")]
        public IActionResult MyApplications()
        {
            var me = User.Identity!.Name!;
            var apps = db.Applications
                         .Include(a => a.Job)
                         .Where(a => a.JobSeekerEmail == me)
                         .OrderByDescending(a => a.CreatedAt)
                         .ToList();
            return View(apps);
        }

        // JobSeeker withdraw
        [Authorize(Roles = "JobSeeker")]
        [HttpPost]
        public IActionResult Withdraw(int id)
        {
            var me = User.Identity!.Name!;
            var app = db.Applications.FirstOrDefault(a => a.Id == id && a.JobSeekerEmail == me);
            if (app != null)
            {
                app.Status = "Withdrawn";
                db.SaveChanges();
                TempData["Info"] = "Application withdrawn";
            }
            return RedirectToAction("MyApplications");
        }
    }
}