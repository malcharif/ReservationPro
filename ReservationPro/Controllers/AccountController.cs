using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using ReservationPro.Models;
using ReservationPro.ViewModels;

namespace ReservationPro.Controllers
{
    public class AccountController : Controller
    {
        private readonly UserManager<ApplicationUser> userManager;
        private readonly SignInManager<ApplicationUser> signInManager;
        private readonly AppDbContext db;
        public AccountController(UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager, AppDbContext db)
        {
            this.userManager = userManager;
            this.signInManager = signInManager;
            this.db = db;
        }

        public IActionResult Index()
        {
            return RedirectToAction(nameof(Login));
        }

        [Authorize]
        [HttpPost]
        public async Task<IActionResult> Logout()
        {
            await signInManager.SignOutAsync();
            return RedirectToAction("Login", "Account");
        }

        [Authorize]
        [HttpGet]
        public ActionResult ChangePassword()
        {

            var username = User.Claims.FirstOrDefault(c => c.Type == ClaimTypes.NameIdentifier).Value;

            // var user = db.Users.Where(x => x.Id == username).FirstOrDefault();

            ViewBag.UserId = username;
            return View();
        }
        [Authorize]
        [HttpPost]
        public async Task<ActionResult> ChangePassword(ChangePassword model)
        {
            ViewBag.UserId = User.Claims.FirstOrDefault(c => c.Type == ClaimTypes.NameIdentifier).Value;

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var user = db.Users.SingleOrDefault(x => x.Id == model.UserId);
            if (user == null)
            {
                ModelState.AddModelError("", "لم يتم العثور على المستخدم");
                return View(model);
            }
            if ((await userManager.CheckPasswordAsync(user, model.OldPassword)) == false)
            {
                ModelState.AddModelError("", "كلمة المرور خاطئة");
                return View(model);
            }
            var NewHashedPass = userManager.PasswordHasher.HashPassword(user, model.NewPassword);
            user.PasswordHash = NewHashedPass;
            var res = await userManager.UpdateAsync(user);

            await db.SaveChangesAsync();
            //return RedirectToAction("Logout", "Account");
            await signInManager.SignOutAsync();
            return RedirectToAction("Login", "Account");

        }

        [Authorize(Roles = "admin")]
        public IActionResult UserProfile()
        {

            var username = User.Claims.FirstOrDefault(c => c.Type == ClaimTypes.NameIdentifier).Value;


            return RedirectToAction("Detail", "Users", new { Id = username });

        }

        [Authorize(Roles = "admin")]
        [HttpGet]
        public IActionResult Register()
        {
            ViewData["BranchID"] = new SelectList(db.BranchesTbls, "BranchID", "BranchName");
            ViewData["RoleName"] = new SelectList(db.Roles, "Name", "Name");
            return View();
        }

        [Authorize(Roles = "admin")]
        [HttpPost]
        public async Task<IActionResult> Register(RegisterViewModel model)
        {
            if (ModelState.IsValid)
            {
                // Copy data from RegisterViewModel to 

                var user = new ApplicationUser
                {
                    UserName = model.Username,
                    Email = model.Email,
                    BranchID = model.BranchID,
                    FirstName = model.FirstName,
                    MiddleName = model.MiddleName,
                    LastName = model.LastName,
                };
                // Store user data in AspNetUsers database table
                var result = await userManager.CreateAsync(user, model.Password);
                // If user is successfully created, sign-in the user using
                // SignInManager and redirect to index action of HomeController
                if (result.Succeeded)
                {
                    // NOTE: Role Normalized Name must be uppercased -- this is done by default
                    await userManager.AddToRoleAsync(user, model.RoleName);
                    //await userManager.AddToRolesAsync(user, appRoles.AsEnumerable<ApplicationRole>());
                    //await userManager.AddToRoleAsync(user,model.Name);

                    if (signInManager.IsSignedIn(User) && User.IsInRole("admin"))
                    {
                        return RedirectToAction("ListUsers", "Administration");
                    }
                    // DO NOT SIGN IN WHEN CREATING A NEW USER
                    //await signInManager.SignInAsync(user, isPersistent: false);
                    return RedirectToAction("Index", "Home");
                }
                // If there are any errors, add them to the ModelState object
                // which will be displayed by the validation summary tag helper
                foreach (var error in result.Errors)
                {
                    ModelState.AddModelError(string.Empty, error.Description);
                }
            }
            return View(model);
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult Login(string returnUrl = "")
        {
            var model = new LoginViewModel { ReturnUrl = returnUrl };
            return View(model);
        }

        [HttpPost]
        [AllowAnonymous]
        public async Task<IActionResult> Login(LoginViewModel model)
        {
            if (!ModelState.IsValid)
            {
                ModelState.AddModelError("", ".اسم المستخدم أو/و كلمة المرور خاطئين");
                return View(model);
            }

            var result = await signInManager.PasswordSignInAsync(model.UserName, model.Password, false, lockoutOnFailure: true);


            if (!result.Succeeded)
            {
                ModelState.AddModelError("", ".اسم المستخدم أو/و كلمة المرور خاطئين");
                return View(model);
            }

            // account is locked
            var user = db.Users.Where(x => x.UserName == model.UserName).SingleOrDefault();
            if (user == null || user.IsAccountlock)
            {
                // SECURITY: PasswordSignInAsync already issued the auth cookie, revoke it
                await signInManager.SignOutAsync();

                ModelState.AddModelError("", ".الحساب مقفول. يرجى التواصل مع مدير النظام");
                return View(model);
            }

            // redirect
            if (!string.IsNullOrEmpty(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
            {
                return Redirect(model.ReturnUrl);
            }
            else
            {
                // no redirect
                return RedirectToAction("Index", "Home");
            }
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult AccessDenied()
        {
            return View();
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult ErrorPage(string Msg)
        {
            ViewBag.Message = Msg;
            return View();
        }
    }
}