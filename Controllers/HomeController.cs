using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System.Data;

namespace Demo.Controllers;

public class HomeController : Controller
{
    private readonly DB db;

    public HomeController(DB db)
    {
        this.db = db;
    }

    // GET: Home/Index
    public IActionResult Index()
    {
        ViewBag.Members = db.Members;
        
        // Only get active jobs
        var activeJobs = db.Jobs.Where(j => j.Status == "active").OrderBy(j => j.Title).ToList();
        ViewBag.Jobs = activeJobs;

        // Only get image URLs from active jobs
        var jobImages = activeJobs.Select(j => j.ImageURL).Where(img => !string.IsNullOrEmpty(img)).ToList();
        ViewBag.JobImages = jobImages;
        
        return View();
    }



    // ------------------------------------------------------------------------
    // Job Application
    // ------------------------------------------------------------------------

    // GET: Home/Reserve
    [Authorize(Roles = "JobSeeker")]
    public IActionResult Reserve(string imageName)
    {
        // Find the job based on image name
        var job = db.Jobs.FirstOrDefault(j => j.ImageURL == imageName);
        
        var vm = new ApplyVM
        {
            // Set default interview date to tomorrow
            InterviewDate = DateTime.Today.ToDateOnly().AddDays(1),
            JobImageName = imageName,
            JobId = job?.Id
        };

        ViewBag.JobList = new SelectList(db.Jobs.OrderBy(j => j.Title), "Id", "Title");
        return View(vm);
    }

    // POST: Home/Reserve
    [Authorize(Roles = "JobSeeker")]
    [HttpPost]
    public IActionResult Reserve(ApplyVM vm)
    {
        // Validation (1): InterviewDate within 30 days range
        if (ModelState.IsValid("InterviewDate"))
        {
            var a = DateTime.Today.ToDateOnly();
            var b = DateTime.Today.ToDateOnly().AddDays(30);

            if (vm.InterviewDate < a || vm.InterviewDate > b)
            {
                ModelState.AddModelError("InterviewDate", "Interview date must be within the next 30 days.");
            }
        }
        
        if (ModelState.IsValid)
        {
            // Check if the job exists
            var job = db.Jobs.FirstOrDefault(j => j.Id == vm.JobId);
            
            if (job == null)
            {
                ModelState.AddModelError("JobId", "Selected job is not available.");
            }
            else
            {
                // Create new interview record
                var interview = new Interview
                {
                    MemberEmail = User.Identity!.Name!,
                    JobId = job.Id,
                    InterviewDate = vm.InterviewDate,
                    Notes = vm.Notes,
                    Status = "Pending"
                };
                
                db.Interviews.Add(interview);
                db.SaveChanges();

                TempData["Info"] = "Job application submitted successfully.";
                return RedirectToAction("Detail", new { interview.Id });
            }
        }

        ViewBag.JobList = new SelectList(db.Jobs.OrderBy(j => j.Title), "Id", "Title");
        return View(vm);
    }

    // GET: Home/List
    public IActionResult List()
    {
        var m = db.Interviews
                  .Include(i => i.Member)
                  .Include(i => i.Job);

        return View(m);
    }

    // POST: Home/Reset
    [HttpPost]
    public IActionResult Reset()
    {
        db.Database.ExecuteSqlRaw(@"
            TRUNCATE TABLE [Interviews];
        ");

        return RedirectToAction("List");
    }

    // GET: Home/Detail
    public IActionResult Detail(int id)
    {
        var m = db.Interviews
                  .Include(i => i.Member)
                  .Include(i => i.Job)
                  .FirstOrDefault(i => i.Id == id);

        if (m == null) 
        {
            return RedirectToAction("List");
        }

        return View(m);
    }

    // GET: Home/Status
    public IActionResult Status(DateOnly? month)
    {
        var m = month.GetValueOrDefault(DateTime.Today.ToDateOnly());

        // Min = First day of the month
        // Max = First day of next month
        var min = new DateOnly(m.Year, m.Month, 1);
        var max = min.AddMonths(1);

        ViewBag.Min = min;
        ViewBag.Max = max;

        // 1. Initialize dictionary
        // ------------------------
        // Dictionary<Job, Dictionary<DateOnly, string>>
        // Key   = Job object
        // Value = Dictionary with DateOnly as key and status as value
        //
        // dict[J001][2022-12-01] = "Pending"
        // dict[J001][2022-12-02] = "Accepted"
        // dict[J002][2022-12-03] = "Rejected"

        var dict = db.Jobs
                     .OrderBy(j => j.Id)
                     .ToDictionary(j => j, j => new Dictionary<DateOnly, string>());

        // 2. Retrieve interview records
        var interviews = db.Interviews
                          .Where(i => i.InterviewDate >= min && i.InterviewDate < max)
                          .ToList();

        // 3. Update dictionary
        foreach (var interview in interviews)
        {
            if (dict.ContainsKey(interview.Job))
            {
                dict[interview.Job][interview.InterviewDate] = interview.Status.ToLower();
            }
        }

        return View(dict);
        // -------------------------------
        // Example: 2024-12-01 (min) ... 2025-01-01 (max)
    }
    
    // POST: Home/UpdateStatus
    [HttpPost]
    [Authorize(Roles = "Admin")]
    public IActionResult UpdateStatus(int id, string status)
    {
        var interview = db.Interviews.FirstOrDefault(i => i.Id == id);
        
        if (interview != null)
        {
            interview.Status = status;
            db.SaveChanges();
            TempData["Info"] = $"Interview status updated to {status}";
        }
        else
        {
            TempData["Error"] = "Interview not found";
        }
        
        return RedirectToAction("List");
    }
}
