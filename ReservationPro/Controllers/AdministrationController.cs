using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ReservationPro.Models;
using ReservationPro.ViewModels;

namespace ReservationPro.Controllers
{
    [Authorize(Roles = "admin")]
    public class AdministrationController : Controller
    {
        private readonly RoleManager<ApplicationRole> roleManager;
        private readonly UserManager<ApplicationUser> userManager;
        private readonly SignInManager<ApplicationUser> signInManager;
        private readonly ILogger<AdministrationController> logger;
        private readonly AppDbContext db;

        public AdministrationController(RoleManager<ApplicationRole> roleManager,
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager,
            ILogger<AdministrationController> logger,
            AppDbContext db)
        {
            this.roleManager = roleManager;
            this.userManager = userManager;
            this.signInManager = signInManager;
            this.logger = logger;
            this.db = db;
        }

        public IActionResult Index()
        {
            return RedirectToAction(nameof(ListUsers));
        }
       
        [HttpGet]
        public IActionResult ListUsers(string UName)
        {
            var users = userManager.Users.ToList();
            return View(users);
        }


        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult UnlockUser(string Id)
        {
            var us = db.Users.SingleOrDefault(x => x.Id == Id);

            // (previously crashed with NullReferenceException for an unknown Id)
            if (us != null && us.IsAccountlock)
            {
                us.IsAccountlock = false;
                // also clear any automatic lockout from failed logins
                us.LockoutEnd = null;
                us.AccessFailedCount = 0;
                db.SaveChanges();
                logger.LogWarning("User {Target} unlocked by {Admin}", us.UserName, User.Identity?.Name);
            }

            return RedirectToAction("ListUsers");
            //RedirectToAction("ListUsers", "Administration");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult lockUser(string Id)
        {
            var us = db.Users.SingleOrDefault(x => x.Id == Id);

            if (us != null && !us.IsAccountlock && !IsCurrentUser(us.Id))
            {
                us.IsAccountlock = true;
                // SECURITY: rotate the security stamp so the user's open sessions are
                // rejected within the validation interval (5 min). Before, a locked
                // user stayed logged in until the cookie expired.
                us.SecurityStamp = Guid.NewGuid().ToString();
                db.SaveChanges();
                logger.LogWarning("User {Target} locked by {Admin}", us.UserName, User.Identity?.Name);
            }

            //return View(us);
            return RedirectToAction("ListUsers", "Administration");
        }

        public IActionResult ListRoles()
        {
            var roles = roleManager.Roles;
            return View(roles);
        }
        [HttpGet]
        public IActionResult CreateRole()
        {
            return View();
        }

        [HttpPost]
        public async Task<IActionResult> CreateRole(CreateRoleViewModel model)
        {
            if (ModelState.IsValid)
            {
                // We just need to specify a unique role name to create a new role
                ApplicationRole ApplicationRole = new ApplicationRole
                {
                    Name = model.RoleName
                };

                // Saves the role in the underlying AspNetRoles table
                IdentityResult result = await roleManager.CreateAsync(ApplicationRole);

                if (result.Succeeded)
                {
                    return RedirectToAction("index", "home");
                }

                foreach (IdentityError error in result.Errors)
                {
                    ModelState.AddModelError("", error.Description);
                }
            }

            return View(model);
        }

        // Role ID is passed from the URL to the action
        [HttpGet]
        public async Task<IActionResult> EditRole(string id)
        {
            // Find the role by Role ID
            var role = await roleManager.FindByIdAsync(id);

            if (role == null)
            {
                ViewBag.ErrorMessage = $"Role with Id = {id} cannot be found";
                return RedirectToAction("ErrorPage", "Account", new { Msg = "لايوجد صلاحية معرفة" });

                // return RedirectToAction("ErrorPage", "Account", new { Msg = "العنصر المطلوب غير موجود" });
            }

            var model = new EditRoleViewModel
            {
                Id = role.Id,
                RoleName = role.Name
            };

            // Retrieve all the Users
            foreach (var user in userManager.Users)
            {
                // If the user is in this role, add the username to
                // Users property of EditRoleViewModel. This model
                // object is then passed to the view for display
                if (await userManager.IsInRoleAsync(user, role.Name))
                {
                    model.Users.Add(user.UserName);
                }
            }

            return View(model);
        }

        // This action responds to HttpPost and receives EditRoleViewModel
        [HttpPost]
        public async Task<IActionResult> EditRole(EditRoleViewModel model)
        {
            var role = await roleManager.FindByIdAsync(model.Id);

            if (role == null)
            {
                ViewBag.ErrorMessage = $"Role with Id = {model.Id} cannot be found";
                return RedirectToAction("ErrorPage", "Account", new { Msg = "لايوجد صلاحية معرفة" });

            }
        
            else
            {
                role.Name = model.RoleName;

                // Update the Role using UpdateAsync
                var result = await roleManager.UpdateAsync(role);

                if (result.Succeeded)
                {
                    return RedirectToAction("ListRoles");
                }

                foreach (var error in result.Errors)
                {
                    ModelState.AddModelError("", error.Description);
                }

                return View(model);
            }
        }


        [HttpGet]
        public async Task<IActionResult> EditUsersInRole(string roleId)
        {
            ViewBag.roleId = roleId;

            var role = await roleManager.FindByIdAsync(roleId);

            if (role == null)
            {
                ViewBag.ErrorMessage = $"Role with Id = {roleId} cannot be found";
                return RedirectToAction("ErrorPage", "Account", new { Msg = "العنصر المطلوب غير موجود" });
            }

            var model = new List<UserRoleViewModel>();

            foreach (var user in userManager.Users)
            {
                var userRoleViewModel = new UserRoleViewModel
                {
                    UserId = user.Id,
                    UserName = user.UserName
                };

                if (await userManager.IsInRoleAsync(user, role.Name))
                {
                    userRoleViewModel.IsSelected = true;
                }
                else
                {
                    userRoleViewModel.IsSelected = false;
                }

                model.Add(userRoleViewModel);
            }

            return View(model);
        }


        [HttpPost]
        public async Task<IActionResult> EditUsersInRole(List<UserRoleViewModel> model, string roleId)
        {
            var role = await roleManager.FindByIdAsync(roleId);

            if (role == null)
            {
                ViewBag.ErrorMessage = $"Role with Id = {roleId} cannot be found";
                return RedirectToAction("ErrorPage", "Account", new { Msg = "العنصر المطلوب غير موجود" });
            }

            for (int i = 0; i < model.Count; i++)
            {
                var user = await userManager.FindByIdAsync(model[i].UserId);
                if (user == null)
                {
                    continue;
                }
                // an admin cannot remove their own admin role (would lock everyone out)
                if (!model[i].IsSelected && role.Name == "admin" && IsCurrentUser(user.Id))
                {
                    continue;
                }

                IdentityResult result = null;

                if (model[i].IsSelected && !(await userManager.IsInRoleAsync(user, role.Name)))
                {
                    result = await userManager.AddToRoleAsync(user, role.Name);
                }
                else if (!model[i].IsSelected && await userManager.IsInRoleAsync(user, role.Name))
                {
                    result = await userManager.RemoveFromRoleAsync(user, role.Name);
                }
                else
                {
                    continue;
                }

                if (result.Succeeded)
                {
                    if (i < (model.Count - 1))
                        continue;
                    else
                        return RedirectToAction("EditRole", new { Id = roleId });
                }
            }

            return RedirectToAction("EditRole", new { Id = roleId });
        }


        [HttpGet]
        public async Task<IActionResult> EditUser(string id)
        {
            var user = await userManager.FindByIdAsync(id);

            if (user == null)
            {
                ViewBag.ErrorMessage = $"User with Id = {id} cannot be found";
                return RedirectToAction("ErrorPage", "Account", new { Msg = "العنصر المطلوب غير موجود" });
            }

            // GetClaimsAsync retunrs the list of user Claims
            var userClaims = await userManager.GetClaimsAsync(user);
            // GetRolesAsync returns the list of user Roles
            var userRoles = await userManager.GetRolesAsync(user);
            ViewData["BranchID"] = new SelectList(db.BranchesTbls, "BranchID", "BranchName");
            //ViewData["Id"] = new SelectList(db.Roles, "Id", "Name");

            var model = new EditUserViewModel
            {
                Id = user.Id,
                Email = user.Email,
                UserName = user.UserName,
                BranchID = user.BranchID,
                FirstName = user.FirstName,
                MiddleName = user.MiddleName,
                LastName = user.LastName,
                Claims = userClaims.Select(c => c.Value).ToList(),
                Roles = userRoles
            };

            return View(model);
        }


        [HttpPost]
        public async Task<IActionResult> EditUser(EditUserViewModel model)
        {
            var user = await userManager.FindByIdAsync(model.Id);
            //var UsrRole = db.UserRoles.SingleOrDefault(x=>x.UserId==model.Id);
            if (user == null)
            {
                ViewBag.ErrorMessage = $"User with Id = {model.Id} cannot be found";
                return RedirectToAction("ErrorPage", "Account", new { Msg = "العنصر المطلوب غير موجود" });
            }
            else
            {
                user.Email = model.Email;
                user.UserName = model.UserName;
                user.BranchID = model.BranchID;
                user.FirstName = model.FirstName;
                user.MiddleName = model.MiddleName;
                user.LastName = model.LastName;

                var result = await userManager.UpdateAsync(user);
                if (result.Succeeded)
                {
                    return RedirectToAction("ListUsers");
                }

                foreach (var error in result.Errors)
                {
                    ModelState.AddModelError("", error.Description);
                }

                ViewData["BranchID"] = new SelectList(db.BranchesTbls, "BranchID", "BranchName");
                return View(model);
            }
        }


        [HttpPost]
        public async Task<IActionResult> DeleteUser(string id)
        {
            var user = await userManager.FindByIdAsync(id);

            if (user == null)
            {
                ViewBag.ErrorMessage = $"User with Id = {id} cannot be found";
                return RedirectToAction("ErrorPage", "Account", new { Msg = "العنصر المطلوب غير موجود" });
            }
            else
            {
                if (IsCurrentUser(user.Id))
                {
                    return RedirectToAction("ErrorPage", "Account", new { Msg = "لا يمكن حذف حسابك الحالي" });
                }

                var result = await userManager.DeleteAsync(user);

                if (result.Succeeded)
                {
                    logger.LogWarning("User {Target} deleted by {Admin}", user.UserName, User.Identity?.Name);
                    return RedirectToAction("ListUsers");
                }

                // (previously returned View("ListUsers") with no model, which crashed)
                return RedirectToAction("ErrorPage", "Account", new { Msg = string.Join(" ", result.Errors.Select(e => e.Description)) });
            }
        }
        [HttpPost]
        public async Task<IActionResult> DeleteRole(string id)
        {
            var role = await roleManager.FindByIdAsync(id);

            if (role == null)
            {
                ViewBag.ErrorMessage = $"Role with Id = {id} cannot be found";
                return RedirectToAction("ErrorPage", "Account", new { Msg = "العنصر المطلوب غير موجود" });
            }
            else
            {
                try
                {
                    var result = await roleManager.DeleteAsync(role);

                    if (result.Succeeded)
                    {
                        return RedirectToAction("ListRoles");
                    }

                    return RedirectToAction("ErrorPage", "Account", new { Msg = string.Join(" ", result.Errors.Select(e => e.Description)) });
                }
                // If the exception is DbUpdateException, we know we are not able to
                // delete the role as there are users in the role being deleted
                catch (DbUpdateException ex)
                {
                    logger.LogError($"Exception Occured : {ex}");
                    return RedirectToAction("ErrorPage", "Account", new { Msg = $"لا يمكن حذف الصلاحية {role.Name} لأنها مرتبطة بمستخدمين. أزل المستخدمين منها أولاً" });
                }
            }
        }



        [HttpGet]
        public async Task<IActionResult> ManageUserRoles(string userId)
        {
            ViewBag.userId = userId;

            var user = await userManager.FindByIdAsync(userId);
            //var user = db.Users.Where(u => u.Id == userId).FirstOrDefault();
            var userRoles = db.UserRoles.Where(ur => ur.UserId == userId).Select(ur => ur.RoleId).ToList();

            if (user == null)
            {
                ViewBag.ErrorMessage = $"User with Id = {userId} cannot be found";
                return RedirectToAction("ErrorPage", "Account", new { Msg = "العنصر المطلوب غير موجود" });
            }

            var model = new List<UserRolesViewModel>();

            foreach (var role in roleManager.Roles)
            {
                var userRolesViewModel = new UserRolesViewModel
                {
                    RoleId = role.Id,
                    RoleName = role.Name
                };

                //var isUserInRole = await userManager.IsInRoleAsync(user, role.Name);
                var isUserInRole = userRoles.Contains(role.Id);
                if (isUserInRole)
                {
                    userRolesViewModel.IsSelected = true;
                }
                else
                {
                    userRolesViewModel.IsSelected = false;
                }

                model.Add(userRolesViewModel);
            }

            return View(model);
        }



        [HttpPost]
        public async Task<IActionResult>
            ManageUserRoles(List<UserRolesViewModel> model, string userId)
        {
            var user = await userManager.FindByIdAsync(userId);

            if (user == null)
            {
                ViewBag.ErrorMessage = $"User with Id = {userId} cannot be found";
                return RedirectToAction("ErrorPage", "Account", new { Msg = "العنصر المطلوب غير موجود" });
            }

            // an admin cannot remove their own admin role (would lock everyone out)
            if (IsCurrentUser(user.Id) && !model.Any(x => x.IsSelected && x.RoleName == "admin"))
            {
                return RedirectToAction("ErrorPage", "Account", new { Msg = "لا يمكنك إزالة صلاحية المدير عن حسابك الحالي" });
            }

            var roles = await userManager.GetRolesAsync(user);
            var result = await userManager.RemoveFromRolesAsync(user, roles);

            if (!result.Succeeded)
            {
                ModelState.AddModelError("", "Cannot remove user existing roles");
                return View(model);
            }

            result = await userManager.AddToRolesAsync(user,
                model.Where(x => x.IsSelected).Select(y => y.RoleName));

            if (!result.Succeeded)
            {
                ModelState.AddModelError("", "Cannot add selected roles to user");
                return View(model);
            }

            // roles changed: end the user's other sessions so new permissions apply
            await userManager.UpdateSecurityStampAsync(user);
            logger.LogWarning("Roles of {Target} changed by {Admin}", user.UserName, User.Identity?.Name);

            return RedirectToAction("EditUser", new { Id = userId });
        }

        private bool IsCurrentUser(string userId)
        {
            return userId == userManager.GetUserId(User);
        }


    }
}