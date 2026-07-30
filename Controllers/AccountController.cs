using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Net.Mail;

namespace Demo.Controllers;

public class AccountController : Controller
{
    private readonly DB db;
    private readonly IWebHostEnvironment en;
    private readonly Helper hp;
    private readonly SmsService sms;

    public AccountController(DB db, IWebHostEnvironment en, Helper hp, SmsService sms)
    {
        this.db = db;
        this.en = en;
        this.hp = hp;
        this.sms = sms;
    }

    // GET: Account/Login
    public IActionResult Login()
    {
        return View();
    }

    // In-memory login attempt tracking (temporary lockout)
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, (int Count, DateTime? Until)> _loginAttempts = new();

    // POST: Account/Login
    [HttpPost]
    public IActionResult Login(LoginVM vm, string? returnURL)
    {
        var key = (vm.Email ?? string.Empty).Trim().ToLowerInvariant();
        if (_loginAttempts.TryGetValue(key, out var info) && info.Until.HasValue && info.Until.Value > DateTime.UtcNow)
        {
            var left = (int)(info.Until.Value - DateTime.UtcNow).TotalSeconds;
            ModelState.AddModelError("", $"Too many failed attempts. Try again in {left} seconds.");
        }

        var u = db.Users.Find(vm.Email);

        if (ModelState.IsValid && (u == null || !hp.VerifyPassword(u.Hash, vm.Password)))
        {
            var next = info.Count + 1;
            DateTime? until = null;
            if (next >= 3) { until = DateTime.UtcNow.AddMinutes(5); next = 0; }
            _loginAttempts[key] = (next, until);
            ModelState.AddModelError("", "Login credentials not matched.");
        }
        else if (ModelState.IsValid && u!.IsBanned)
        {
            ModelState.AddModelError("", "Your account has been banned. Please contact support.");
        }

        if (ModelState.IsValid)
        {
            // success -> reset counter
            _loginAttempts.TryRemove(key, out _);

            var role = (u is Member) ? "JobSeeker" : u!.Role;
            string displayName = u!.Name;
            string? photo = (u is Member mm) ? mm.PhotoURL : (u is Employer ee) ? ee.PhotoURL : "admin.jpg";
            hp.SignIn(u!.Email, role, vm.RememberMe, displayName, photo);
            
            if (!string.IsNullOrEmpty(returnURL))
            {
                return Redirect(returnURL);
            }
            return RedirectToAction("Index", "Home");
        }
        
        return View(vm);
    }

    // GET: Account/Logout
    public IActionResult Logout(string? returnURL)
    {
        hp.SignOut();
        return RedirectToAction("Index", "Home");
    }

    // GET: Account/AccessDenied
    public IActionResult AccessDenied(string? returnURL)
    {
        return View();
    }



    // ------------------------------------------------------------------------
    // Others
    // ------------------------------------------------------------------------

    // GET: Account/CheckEmail
    public bool CheckEmail(string email)
    {
        return !db.Users.Any(u => u.Email == email);
    }

    // GET: Account/Register
    public IActionResult Register()
    {
        return View();
    }

    // POST: Account/Register (JobSeeker)
    [HttpPost]
    public IActionResult Register(RegisterVM vm)
    {
        if (ModelState.IsValid("Email") &&
            db.Users.Any(u => u.Email == vm.Email))
        {
            ModelState.AddModelError("Email", "Duplicated Email.");
        }

        if (ModelState.IsValid("Photo") && vm.Photo != null)
        {
            var err = hp.ValidatePhoto(vm.Photo);
            if (err != "") ModelState.AddModelError("Photo", err);
        }
        
        if (ModelState.IsValid)
        {
            db.Members.Add(new()
            {
                Email = vm.Email,
                Hash = hp.HashPassword(vm.Password),
                Name = vm.Name,
                PhotoURL = hp.SavePhoto(vm.Photo, "photos"),
                PhoneNumber = vm.PhoneNumber
            });
            db.SaveChanges();

            return RedirectToAction("Login");
        }

        return View(vm);
    }

    // GET: Account/RegisterEmployer
    public IActionResult RegisterEmployer()
    {
        return View(new RegisterVM());
    }

    // POST: Account/RegisterEmployer (Employer)
    [HttpPost]
    public IActionResult RegisterEmployer(RegisterVM vm)
    {
        if (ModelState.IsValid("Email") &&
            db.Users.Any(u => u.Email == vm.Email))
        {
            ModelState.AddModelError("Email", "Duplicated Email.");
        }

        if (ModelState.IsValid("Photo") && vm.Photo != null)
        {
            var err = hp.ValidatePhoto(vm.Photo);
            if (err != "") ModelState.AddModelError("Photo", err);
        }

        if (ModelState.IsValid)
        {
            db.Employers.Add(new()
            {
                Email = vm.Email,
                Hash = hp.HashPassword(vm.Password),
                Name = vm.Name,
                PhoneNumber = vm.PhoneNumber,
                PhotoURL = hp.SavePhoto(vm.Photo, "photos")
            });
            db.SaveChanges();

            return RedirectToAction("Login");
        }

        return View(vm);
    }

    // GET: Account/UpdatePassword
    [Authorize]
    public IActionResult UpdatePassword()
    {
        return View();
    }

    // POST: Account/UpdatePassword
    [Authorize]
    [HttpPost]
    public IActionResult UpdatePassword(UpdatePasswordVM vm)
    {
        var u = db.Users.Find(User.Identity!.Name);
        if (u == null) return RedirectToAction("Index", "Home");

        if (!hp.VerifyPassword(u.Hash, vm.Current))
        {
            ModelState.AddModelError("Current", "Current Password not matched.");
        }

        if (ModelState.IsValid)
        {
            u.Hash = hp.HashPassword(vm.New);
            db.SaveChanges();

            TempData["Info"] = "Password updated.";
            return RedirectToAction();
        }

        return View();
    }

    // GET: Account/UpdateProfile (All roles)
    [Authorize]
    public IActionResult UpdateProfile()
    {
        var email = User.Identity!.Name!;
        var role = db.Users.Find(email)!.Role;

        if (role == nameof(Member))
        {
            var m = db.Members.Find(email)!;
            var vm = new UpdateProfileVM { Email = m.Email, Name = m.Name, PhoneNumber = m.PhoneNumber, PhotoURL = m.PhotoURL };
            return View(vm);
        }
        else if (role == nameof(Employer))
        {
            var e = db.Employers.Find(email)!;
            var vm = new UpdateProfileVM { Email = e.Email, Name = e.Name, PhoneNumber = e.PhoneNumber, PhotoURL = e.PhotoURL };
            return View(vm);
        }
        else // Admin
        {
            var a = db.Admins.Find(email)!;
            var currentPhoto = User.FindFirst("photo")?.Value;
            var vm = new UpdateProfileVM { Email = a.Email, Name = a.Name, PhotoURL = string.IsNullOrEmpty(currentPhoto) ? "admin.jpg" : currentPhoto };
            return View(vm);
        }
    }

    // POST: Account/UpdateProfile (All roles)
    [Authorize]
    [HttpPost]
    public IActionResult UpdateProfile(UpdateProfileVM vm)
    {
        var email = User.Identity!.Name!;
        var role = db.Users.Find(email)!.Role;

        if (vm.Photo != null)
        {
            var err = hp.ValidatePhoto(vm.Photo);
            if (err != "") ModelState.AddModelError("Photo", err);
        }

        if (!ModelState.IsValid)
        {
            // Refill view model with current data to preserve photo preview
            vm.Email = email;
            
            // Get current PhotoURL from database to maintain photo preview
            if (role == nameof(Member))
            {
                var m = db.Members.Find(email)!;
                vm.PhotoURL = m.PhotoURL;
            }
            else if (role == nameof(Employer))
            {
                var e = db.Employers.Find(email)!;
                vm.PhotoURL = e.PhotoURL;
            }
            else // Admin
            {
                vm.PhotoURL = "admin.jpg";
            }
            
            return View(vm);
        }

        if (role == nameof(Member))
        {
            var m = db.Members.Find(email)!;
            m.Name = vm.Name;
            m.PhoneNumber = vm.PhoneNumber;
            if (vm.Photo != null)
            {
                hp.DeletePhoto(m.PhotoURL, "photos");
                m.PhotoURL = hp.SavePhoto(vm.Photo, "photos");
            }
        }
        else if (role == nameof(Employer))
        {
            var e = db.Employers.Find(email)!;
            e.Name = vm.Name;
            e.PhoneNumber = vm.PhoneNumber;
            if (vm.Photo != null)
            {
                hp.DeletePhoto(e.PhotoURL, "photos");
                e.PhotoURL = hp.SavePhoto(vm.Photo, "photos");
            }
        }
        else // Admin basic
        {
            var a = db.Admins.Find(email)!;
            a.Name = vm.Name;
            // Support admin photo upload without DB persistence: save file and manage via claims
            if (vm.Photo != null)
            {
                var currentClaimPhoto = User.FindFirst("photo")?.Value;
                if (!string.IsNullOrEmpty(currentClaimPhoto) && currentClaimPhoto != "admin.jpg")
                {
                    hp.DeletePhoto(currentClaimPhoto, "photos");
                }
                var newFile = hp.SavePhoto(vm.Photo, "photos");
                // Temporarily store in TempData to feed into claims update below
                TempData["_AdminNewPhoto"] = newFile;
            }
        }

        db.SaveChanges();
        
        // Update authentication claims to reflect new photo and name immediately
        string newPhotoUrl = "";
        string newDisplayName = "";
        
        if (role == nameof(Member))
        {
            var m = db.Members.Find(email)!;
            newPhotoUrl = m.PhotoURL ?? "";
            newDisplayName = m.Name;
        }
        else if (role == nameof(Employer))
        {
            var e = db.Employers.Find(email)!;
            newPhotoUrl = e.PhotoURL ?? "";
            newDisplayName = e.Name;
        }
        else // Admin
        {
            var a = db.Admins.Find(email)!;
            var uploaded = TempData["_AdminNewPhoto"] as string;
            if (!string.IsNullOrEmpty(uploaded))
            {
                newPhotoUrl = uploaded;
            }
            else
            {
                // keep existing claim photo if any, else default
                newPhotoUrl = User.FindFirst("photo")?.Value ?? "admin.jpg";
            }
            newDisplayName = a.Name;
        }
        
        hp.UpdateUserClaims(email, role, newDisplayName, newPhotoUrl);
        
        TempData["Info"] = "Profile updated.";
        return RedirectToAction();
    }

    // GET: Account/ResetPassword
    public IActionResult ResetPassword()
    {
        return View();
    }

    // POST: Account/ResetPassword
    [HttpPost]
    public IActionResult ResetPassword(ResetPasswordVM vm)
    {
        var u = db.Users.Find(vm.Email);

        if (u == null)
        {
            ModelState.AddModelError("Email", "Email not found.");
        }

        if (ModelState.IsValid)
        {
            string password = hp.RandomPassword();

            u!.Hash = hp.HashPassword(password);
            db.SaveChanges();

            // Send reset password email
            SendResetPasswordEmail(u, password);

            TempData["Info"] = $"Password reset. Check your email.";
            return RedirectToAction();
        }

        return View();
    }

    // POST: Account/ResetMyPassword removed per request

    private void SendResetPasswordEmail(User u, string password)
    {
        var mail = new MailMessage();
        mail.To.Add(new MailAddress(u.Email, u.Name));
        mail.Subject = "Reset Password";
        mail.IsBodyHtml = true;

        var url = Url.Action("Login", "Account", null, "https");

        var path = u switch
        {
            Admin    => Path.Combine(en.WebRootPath, "photos", "admin.jpg"),
            Member m => Path.Combine(en.WebRootPath, "photos", m.PhotoURL),
            _        => "",
        };

        var att = new Attachment(path);
        mail.Attachments.Add(att);
        att.ContentId = "photo";

        mail.Body = $@"
            <img src='cid:photo' style='width: 200px; height: 200px;
                                        border: 1px solid #333'>
            <p>Dear {u.Name},<p>
            <p>Your password has been reset to:</p>
            <h1 style='color: red'>{password}</h1>
            <p>
                Please <a href='{url}'>login</a>
                with your new password.
            </p>
            <p>From, 🐱 Super Admin</p>
        ";

        hp.SendEmail(mail);
    }
}
