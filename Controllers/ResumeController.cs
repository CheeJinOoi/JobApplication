using Demo.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Demo.Controllers
{
    [Authorize(Roles = "JobSeeker")]
    public class ResumeController : Controller
    {
        private readonly DB db;
        private readonly IWebHostEnvironment env;
        public ResumeController(DB db, IWebHostEnvironment env) { this.db = db; this.env = env; }

        // GET: /Resume/Edit
        public IActionResult Edit()
        {
            var me = User.Identity!.Name!;
            var r = db.Resumes.Find(me);
            var vm = new ResumeVM
            {
                FullName = r?.FullName,
                Education = r?.Education,
                Experience = r?.Experience,
                Skills = r?.Skills,
                FileName = r?.FileName
            };
            return View(vm);
        }

        // POST: /Resume/Edit
        [HttpPost]
        public IActionResult Edit(ResumeVM vm)
        {
            var me = User.Identity!.Name!;
            var r = db.Resumes.Find(me);
            if (r == null)
            {
                r = new Resume { JobSeekerEmail = me };
                db.Resumes.Add(r);
            }
            r.FullName = vm.FullName;
            r.Education = vm.Education;
            r.Experience = vm.Experience;
            r.Skills = vm.Skills;

            if (vm.File != null)
            {
                var ext = System.IO.Path.GetExtension(vm.File.FileName).ToLowerInvariant();
                if (ext == ".pdf" || ext == ".doc" || ext == ".docx")
                {
                    var file = Guid.NewGuid().ToString("n") + ext;
                    var path = System.IO.Path.Combine(env.WebRootPath, "docs", file);
                    System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
                    using var fs = System.IO.File.Create(path);
                    vm.File.CopyTo(fs);
                    r.FileName = file;
                }
                else
                {
                    ModelState.AddModelError("File", "Only PDF/DOC/DOCX allowed");
                    return View(vm);
                }
            }

            db.SaveChanges();
            TempData["Info"] = "Resume saved";
            return RedirectToAction();
        }
    }
}