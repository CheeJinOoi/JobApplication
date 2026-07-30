using Demo.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Identity;

namespace Demo.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AdminController : Controller
    {
        private readonly DB db;
        private readonly Helper hp;
        
        public AdminController(DB db, Helper hp)
        {
            this.db = db;
            this.hp = hp;
        }

        // GET: /Admin/Dashboard
        public IActionResult Dashboard()
        {
            var stats = new
            {
                Users = db.Users.Count(),
                Jobs = db.Jobs.Count(),
                Applications = db.Applications.Count()
            };
            return View(stats);
        }

        // GET: /Admin/Users
        public IActionResult Users(string role = null)
        {
            var query = db.Users.AsQueryable();
            
            // Filter by role if specified
            if (!string.IsNullOrEmpty(role))
            {
                if (role == "Admin")
                    query = db.Admins.AsQueryable();
                else if (role == "Member")
                    query = db.Members.AsQueryable();
                else if (role == "Employer")
                    query = db.Employers.AsQueryable();
            }
            
            var users = query.OrderBy(u => u.Email).ToList();
            ViewBag.CurrentRole = role; // Pass the current role to the view
            return View(users);
        }

        // POST: /Admin/Ban
        [HttpPost]
        public IActionResult Ban(string? email, bool? banned, string? id, string? action)
        {
            // Accept both patterns: (email, banned) and (id, action)
            var targetEmail = email ?? id;
            var isBanned = banned ?? string.Equals(action, "ban", StringComparison.OrdinalIgnoreCase);
            if (string.IsNullOrEmpty(targetEmail)) return RedirectToAction("Users");

            var u = db.Users.Find(targetEmail);
            if (u != null)
            {
                // Add IsBanned flag dynamically: if property exists
                var prop = typeof(User).GetProperty("IsBanned");
                if (prop != null)
                {
                    prop.SetValue(u, isBanned);
                    db.SaveChanges();
                    TempData["Info"] = isBanned ? "User banned" : "User unbanned";
                }
            }
            return RedirectToAction("Users", new { role = "All" });
        }

        // GET: /Admin/Jobs
        public IActionResult Jobs()
        {
            var jobs = db.Jobs.OrderByDescending(j => j.Id).ToList();
            return View(jobs);
        }

        // POST: /Admin/UpdateJobStatus
        [HttpPost]
        public IActionResult UpdateJobStatus(string id, string status)
        {
            var j = db.Jobs.Find(id);
            if (j != null)
            {
                j.Status = status;
                db.SaveChanges();
                TempData["Info"] = "Job status updated";
            }
            return RedirectToAction("Jobs");
        }

        // POST: /Admin/DeleteJob
        [HttpPost]
        public IActionResult DeleteJob(string id)
        {
            var j = db.Jobs.Find(id);
            if (j != null)
            {
                // Store the image URL before removing the job
                string imageUrl = j.ImageURL;
                
                db.Jobs.Remove(j);
                db.SaveChanges();
                
                // Delete the image file from the filesystem if it exists and is not the default image
                if (!string.IsNullOrEmpty(imageUrl) && imageUrl != "photo.jpg")
                {
                    hp.DeletePhoto(imageUrl, "jobs");
                }
                
                TempData["Info"] = "Job removed";
            }
            return RedirectToAction("Jobs");
        }

        // GET: /Admin/RegisterAdmin
        public IActionResult RegisterAdmin()
        {
            return View();
        }

        // POST: /Admin/RegisterAdmin
        [HttpPost]
        public IActionResult RegisterAdmin(RegisterAdminVM vm)
        {
            if (ModelState.IsValid("Email") &&
                db.Users.Any(u => u.Email == vm.Email))
            {
                ModelState.AddModelError("Email", "Duplicated Email.");
            }
            
            if (ModelState.IsValid)
            {
                db.Admins.Add(new()
                {
                    Email = vm.Email,
                    Hash = hp.HashPassword(vm.Password),
                    Name = vm.Name
                });
                db.SaveChanges();
                
                TempData["Info"] = "New admin account created successfully";
                return RedirectToAction("Users");
            }
            
            return View(vm);
        }

        // Interviews functionality removed as it's now managed by employers
    }
}