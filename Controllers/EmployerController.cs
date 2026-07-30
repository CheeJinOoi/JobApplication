using Demo.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Demo.Controllers
{
    [Authorize(Roles = "Employer")]
    public class EmployerController : Controller
    {
        private readonly DB db;
        private readonly Helper hp;
        private readonly IWebHostEnvironment env;

        public EmployerController(DB db, Helper hp, IWebHostEnvironment env)
        {
            this.db = db; this.hp = hp; this.env = env;
        }

        // GET: /Employer/Jobs
        public IActionResult Jobs()
        {
            var me = User.Identity!.Name!;
            var jobs = db.Jobs.Where(j => j.EmployerEmail == me).OrderByDescending(j => j.Id).ToList();
            return View(jobs);
        }

        // GET: /Employer/EditJob/{id?}
        public IActionResult EditJob(string? id)
        {
            // Get the current logged-in employer's email
            var currentEmployerEmail = User.Identity!.Name!;
            
            // Retrieve company profile to get location for linking
            var companyProfile = db.CompanyProfiles.Find(currentEmployerEmail);
            var companyLocation = companyProfile?.Location ?? string.Empty;
            
            // Check if this is a new job creation (no ID provided)
            if (string.IsNullOrEmpty(id))
            {
                // CREATE NEW JOB - Pre-fill location with company location
                var newJobViewModel = new JobEditVM();
                newJobViewModel.Location = companyLocation; // Auto-fill with company location
                
                // Pass company data to the view for UI features
                ViewBag.CompanyLocation = companyLocation;
                ViewBag.HasCompanyProfile = companyProfile != null;
                
                return View(newJobViewModel);
            }
            
            // EDIT EXISTING JOB - Load existing job data
            var existingJob = db.Jobs.Find(id);
            if (existingJob == null) return RedirectToAction("Jobs");
            
            // Create view model with existing job data
            var jobEditViewModel = new JobEditVM
            {
                Id = existingJob.Id,
                Title = existingJob.Title,
                Description = existingJob.Description,
                Salary = existingJob.Salary,
                Location = existingJob.Location,
                Type = existingJob.Type,
                Skills = existingJob.Skills,
                Status = existingJob.Status,
                ImageURL = existingJob.ImageURL
            };
            
            // Pass company location data to view for linking functionality
            ViewBag.CompanyLocation = companyLocation;
            ViewBag.HasCompanyProfile = companyProfile != null;
            
            return View(jobEditViewModel);
        }

        // POST: /Employer/EditJob
        [HttpPost]
        public IActionResult EditJob(JobEditVM vm)
        {
            // Check if the form data is valid
            if (!ModelState.IsValid) return View(vm);
            
            // Handle image upload if a photo is provided
            string imageUrl = "photo.jpg"; // Default image
            if (vm.Photo != null)
            {
                // Validate the uploaded photo
                var validationError = hp.ValidatePhoto(vm.Photo);
                if (!string.IsNullOrEmpty(validationError))
                {
                    ModelState.AddModelError("Photo", validationError);
                    return View(vm);
                }
                // Save the photo with appropriate dimensions for job previews
                imageUrl = hp.SavePhoto(vm.Photo, "jobs", 800, 480, SixLabors.ImageSharp.Processing.ResizeMode.Crop);
            }

            // Check if this is a new job or editing an existing one
            if (string.IsNullOrEmpty(vm.Id))
            {
                // CREATE NEW JOB
                // Generate a unique job ID (format: J001, J002, etc.)
                var jobCount = db.Jobs.Count() + 1;
                var jobId = $"J{jobCount.ToString().PadLeft(3, '0')}";
                
                // Create new job record
                var newJob = new Job
                {
                    Id = jobId,
                    Title = vm.Title,
                    Description = vm.Description,
                    Salary = vm.Salary,
                    Location = vm.Location, // This now links to company location if used
                    Type = vm.Type,
                    Skills = vm.Skills,
                    Status = vm.Status,
                    EmployerEmail = User.Identity!.Name, // Current logged-in employer
                    ImageURL = imageUrl
                };
                
                db.Jobs.Add(newJob);
            }
            else
            {
                // UPDATE EXISTING JOB
                var existingJob = db.Jobs.Find(vm.Id);
                if (existingJob == null) return RedirectToAction("Jobs");
                
                // Security check: ensure the employer owns this job
                if (existingJob.EmployerEmail != User.Identity!.Name) return Forbid();
                
                // Update job properties
                existingJob.Title = vm.Title;
                existingJob.Description = vm.Description;
                existingJob.Salary = vm.Salary;
                existingJob.Location = vm.Location; // Updated location (may be from company profile)
                existingJob.Type = vm.Type;
                existingJob.Skills = vm.Skills;
                existingJob.Status = vm.Status;
                
                // Update image only if a new one is provided
                if (vm.Photo != null)
                {
                    existingJob.ImageURL = imageUrl;
                }
            }

            // Save changes to database
            db.SaveChanges();
            TempData["Info"] = "Job saved successfully";
            return RedirectToAction("Jobs");
        }

        // POST: /Employer/DeleteJob/{id}
        [HttpPost]
        public IActionResult DeleteJob(string id)
        {
            var j = db.Jobs.Find(id);
            if (j != null && j.EmployerEmail == User.Identity!.Name)
            {
                // Store the image URL before removing the job
                string imageUrl = j.ImageURL;
                
                db.Jobs.Remove(j);
                db.SaveChanges();
                
                // Delete the image file from the filesystem if it's not the default image
                if (!string.IsNullOrEmpty(imageUrl) && imageUrl != "photo.jpg")
                {
                    hp.DeletePhoto(imageUrl, "jobs");
                }
                
                TempData["Info"] = "Job deleted";
            }
            return RedirectToAction("Jobs");
        }

        // GET: /Employer/Company
        public IActionResult Company()
        {
            var me = User.Identity!.Name!;
            var c = db.CompanyProfiles.Find(me);
            var vm = new CompanyVM
            {
                CompanyName = c?.CompanyName ?? string.Empty,
                Description = c?.Description,
                Location = c?.Location,
                LogoUrl = c?.LogoUrl
            };
            return View(vm);
        }

        // POST: /Employer/Company
        [HttpPost]
        public IActionResult Company(CompanyVM vm)
        {
            if (!ModelState.IsValid) return View(vm);
            var me = User.Identity!.Name!;
            var c = db.CompanyProfiles.Find(me);
            if (c == null)
            {
                c = new CompanyProfile { EmployerEmail = me };
                db.CompanyProfiles.Add(c);
            }
            c.CompanyName = vm.CompanyName;
            c.Description = vm.Description;
            c.Location = vm.Location;
            if (vm.Logo != null)
            {
                // Save logo under wwwroot/images/company
                var file = Guid.NewGuid().ToString("n") + System.IO.Path.GetExtension(vm.Logo.FileName);
                var dir = System.IO.Path.Combine(env.WebRootPath, "images", "company");
                System.IO.Directory.CreateDirectory(dir);
                var path = System.IO.Path.Combine(dir, file);
                using var fs = System.IO.File.Create(path);
                vm.Logo.CopyTo(fs);
                c.LogoUrl = $"/images/company/{file}";
            }

            // Save multiple gallery photos under wwwroot/images/company/{email}
            if (vm.Gallery != null && vm.Gallery.Length > 0)
            {
                var baseDir = System.IO.Path.Combine(env.WebRootPath, "images", "company", me.Replace("@","_"));
                System.IO.Directory.CreateDirectory(baseDir);
                foreach (var f in vm.Gallery)
                {
                    if (f == null || f.Length == 0) continue;
                    if (!f.ContentType.StartsWith("image/")) continue;
                    var file = Guid.NewGuid().ToString("n") + System.IO.Path.GetExtension(f.FileName);
                    var path = System.IO.Path.Combine(baseDir, file);
                    using var fs = System.IO.File.Create(path);
                    f.CopyTo(fs);
                }
            }

            db.SaveChanges();
            TempData["Info"] = "Company profile saved";
            return RedirectToAction();
        }

        // GET: /Employer/Applicants/{id}
        public IActionResult Applicants(string id)
        {
            var me = User.Identity!.Name!;
            var job = db.Jobs.FirstOrDefault(j => j.Id == id && j.EmployerEmail == me);
            if (job == null) return RedirectToAction("Jobs");

            var apps = db.Applications
                         .Include(a => a.Job)
                         .Include(a => a.JobSeeker)
                         .Where(a => a.JobId == id)
                         .OrderByDescending(a => a.CreatedAt)
                         .ToList();
            ViewBag.Job = job;
            // Build resume map for applicants: email -> file name
            var emails = apps.Select(a => a.JobSeekerEmail).Distinct().ToList();
            var resMap = db.Resumes.Where(r => emails.Contains(r.JobSeekerEmail) && r.FileName != null)
                                   .ToDictionary(r => r.JobSeekerEmail, r => r.FileName!);
            ViewBag.Resumes = resMap;
            return View(apps);
        }

        // GET: /Employer/Resume?email={jobSeekerEmail}
        [HttpGet]
        public IActionResult Resume(string email)
        {
            var me = User.Identity!.Name!;
            // Ensure employer has a relation with the applicant via a job application
            bool related = db.Applications.Any(a => a.JobSeekerEmail == email && db.Jobs.Any(j => j.Id == a.JobId && j.EmployerEmail == me));
            if (!related) return Forbid();

            var r = db.Resumes.Find(email);
            if (r == null || string.IsNullOrEmpty(r.FileName)) return NotFound();
            var path = Path.Combine(env.WebRootPath, "docs", r.FileName);
            if (!System.IO.File.Exists(path)) return NotFound();
            var mime = r.FileName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) ? "application/pdf" : "application/octet-stream";
            return PhysicalFile(path, mime, enableRangeProcessing: true);
        }

        // POST: /Employer/UpdateApplicant
        [HttpPost]
        public IActionResult UpdateApplicant(ApplicantUpdateVM vm)
        {
            var app = db.Applications.Include(a => a.Job).FirstOrDefault(a => a.Id == vm.ApplicationId);
            if (app == null) return RedirectToAction("Jobs");
            if (app.Job.EmployerEmail != User.Identity!.Name) return Forbid();
            app.Status = vm.Status;
            db.SaveChanges();
            TempData["Info"] = "Applicant status updated";
            return RedirectToAction("Applicants", new { jobId = app.JobId });
        }
    }
}