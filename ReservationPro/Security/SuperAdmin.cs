using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ReservationPro.Models;
using ReservationPro.ViewModels;

namespace ReservationPro.Security
{
    /// <summary>
    /// The Darsoft super admin account.
    ///  - has the "superadmin" role and every other role (all permissions of every account),
    ///  - is invisible to admins (users list, roles, role members) and cannot be edited, locked, deleted or
    ///    have its roles changed by anyone but itself,
    ///  - nobody else can be given the "superadmin" role from the screens.
    /// The account is created at start-up from configuration (SuperAdmin:UserName / SuperAdmin:Password),
    /// so no password is stored in the source code.
    /// </summary>
    public static class SuperAdmin
    {
        public const string Role = "superadmin";
    }

    /// Creates the super admin account (if configured) and keeps it in every role.
    public sealed class SuperAdminSeeder : IHostedService
    {
        private readonly IServiceProvider _services;
        private readonly IConfiguration _configuration;
        private readonly ILogger<SuperAdminSeeder> _logger;

        public SuperAdminSeeder(IServiceProvider services, IConfiguration configuration, ILogger<SuperAdminSeeder> logger)
        {
            _services = services;
            _configuration = configuration;
            _logger = logger;
        }

        public Task StartAsync(CancellationToken cancellationToken)
        {
            // in the background, with retries: the database may not be reachable yet when IIS starts the site
            _ = Task.Run(async () =>
            {
                for (var attempt = 1; attempt <= 10 && !_stopping.IsCancellationRequested; attempt++)
                {
                    if (await SeedAsync()) return;
                    try { await Task.Delay(TimeSpan.FromSeconds(30), _stopping.Token); } catch (OperationCanceledException) { return; }
                }
            });
            return Task.CompletedTask;
        }

        private readonly CancellationTokenSource _stopping = new CancellationTokenSource();

        private async Task<bool> SeedAsync()
        {
            var cancellationToken = _stopping.Token;
            try
            {
                using var scope = _services.CreateScope();
                var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
                var roles = scope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                if (!await roles.RoleExistsAsync(SuperAdmin.Role))
                {
                    await roles.CreateAsync(new ApplicationRole { Name = SuperAdmin.Role });
                }

                var userName = _configuration["SuperAdmin:UserName"];
                if (string.IsNullOrWhiteSpace(userName)) userName = "darsoft";
                var user = await users.FindByNameAsync(userName);
                if (user == null)
                {
                    var password = _configuration["SuperAdmin:Password"];
                    if (string.IsNullOrWhiteSpace(password))
                    {
                        _logger.LogWarning("[SuperAdmin] account '{User}' does not exist and SuperAdmin:Password is not set: not created", userName);
                        return true;
                    }
                    var branchId = int.TryParse(_configuration["SuperAdmin:BranchID"], out var b) ? b
                        : await db.BranchesTbls.OrderBy(x => x.BranchID).Select(x => x.BranchID).FirstOrDefaultAsync(cancellationToken);
                    user = new ApplicationUser
                    {
                        UserName = userName,
                        Email = _configuration["SuperAdmin:Email"] ?? userName + "@darsoft.local",
                        EmailConfirmed = true,
                        FirstName = "Darsoft",
                        BranchID = branchId,
                    };
                    var created = await users.CreateAsync(user, password);
                    if (!created.Succeeded)
                    {
                        _logger.LogError("[SuperAdmin] could not create '{User}': {Errors}", userName, string.Join("; ", created.Errors.Select(e => e.Description)));
                        return true;
                    }
                    _logger.LogInformation("[SuperAdmin] account '{User}' created", userName);
                }

                // every role, including roles created later by admins
                var allRoles = roles.Roles.Select(r => r.Name).ToList();
                var current = await users.GetRolesAsync(user);
                var missing = allRoles.Where(r => !current.Contains(r)).ToList();
                if (missing.Count > 0) await users.AddToRolesAsync(user, missing);
                if (user.IsAccountlock)
                {
                    user.IsAccountlock = false;
                    await users.UpdateAsync(user);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[SuperAdmin] seeding failed (will retry)");
                return false;
            }
            return true;
        }

        public Task StopAsync(CancellationToken cancellationToken)
        {
            _stopping.Cancel();
            return Task.CompletedTask;
        }
    }

    /// <summary>
    /// Hides and protects the super admin from everyone else, without touching the existing controllers:
    ///  - before an action: any user id / role id argument (or model property) that points at the super admin
    ///    or its role → 404; a role list that tries to give the super admin role → 404,
    ///  - after an action: the super admin user / role is removed from lists shown in views.
    /// </summary>
    public sealed class SuperAdminProtectionFilter : IAsyncActionFilter, IAsyncResultFilter
    {
        private static readonly HashSet<string> IdNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "id", "userId", "roleId" };

        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            if (context.HttpContext.User?.Identity?.IsAuthenticated != true || context.HttpContext.User.IsInRole(SuperAdmin.Role))
            {
                await next();
                return;
            }
            var (userIds, roleId) = await ProtectedIdsAsync(context.HttpContext.RequestServices);
            var protectedIds = new HashSet<string>(userIds, StringComparer.OrdinalIgnoreCase);
            if (roleId != null) protectedIds.Add(roleId);
            if (protectedIds.Count > 0)
            {
                foreach (var kv in context.ActionArguments)
                {
                    if (Touches(kv.Key, kv.Value, protectedIds, roleId, depth: 0))
                    {
                        context.Result = new NotFoundResult();
                        return;
                    }
                }
            }
            await next();
        }

        private static bool Touches(string name, object value, HashSet<string> protectedIds, string roleId, int depth)
        {
            if (value == null || depth > 2) return false;
            if (value is string s) return IdNames.Contains(name) && protectedIds.Contains(s);
            if (value is UserRolesViewModel ur) return roleId != null && string.Equals(ur.RoleId, roleId, StringComparison.OrdinalIgnoreCase) && ur.IsSelected;
            if (value is UserRoleViewModel u) return protectedIds.Contains(u.UserId ?? "");
            if (value is IEnumerable list && !(value is string))
            {
                foreach (var item in list) if (Touches(name, item, protectedIds, roleId, depth + 1)) return true;
                return false;
            }
            var type = value.GetType();
            if (type.IsPrimitive || type.IsEnum || value is DateTime || value is decimal) return false;
            foreach (var p in type.GetProperties())
            {
                if (!p.CanRead || p.GetIndexParameters().Length > 0) continue;
                if (p.PropertyType == typeof(string))
                {
                    if (IdNames.Contains(p.Name) && protectedIds.Contains((string)p.GetValue(value) ?? "")) return true;
                }
                else if (typeof(IEnumerable).IsAssignableFrom(p.PropertyType))
                {
                    if (Touches(p.Name, p.GetValue(value), protectedIds, roleId, depth + 1)) return true;
                }
            }
            return false;
        }

        public async Task OnResultExecutionAsync(ResultExecutingContext context, ResultExecutionDelegate next)
        {
            if (context.HttpContext.User?.Identity?.IsAuthenticated == true && !context.HttpContext.User.IsInRole(SuperAdmin.Role)
                && context.Result is ViewResult view && view.ViewData.Model != null)
            {
                var (userIds, roleId) = await ProtectedIdsAsync(context.HttpContext.RequestServices);
                var ids = new HashSet<string>(userIds, StringComparer.OrdinalIgnoreCase);
                switch (view.ViewData.Model)
                {
                    case IEnumerable<ApplicationUser> users:
                        view.ViewData.Model = users.Where(x => !ids.Contains(x.Id)).ToList();
                        break;
                    case IEnumerable<ApplicationRole> roles:
                        view.ViewData.Model = roles.Where(x => x.Name != SuperAdmin.Role).ToList();
                        break;
                    case List<UserRoleViewModel> members:
                        members.RemoveAll(x => ids.Contains(x.UserId ?? ""));
                        break;
                    case List<UserRolesViewModel> userRoles:
                        userRoles.RemoveAll(x => x.RoleName == SuperAdmin.Role);
                        break;
                    case EditRoleViewModel role:
                        var names = await SuperAdminNamesAsync(context.HttpContext.RequestServices);
                        role.Users?.RemoveAll(n => names.Contains(n));
                        break;
                }
            }
            await next();
        }

        private static async Task<(List<string> userIds, string roleId)> ProtectedIdsAsync(IServiceProvider services)
        {
            var db = services.GetRequiredService<AppDbContext>();
            var roleId = await db.Roles.Where(r => r.Name == SuperAdmin.Role).Select(r => r.Id).FirstOrDefaultAsync();
            if (roleId == null) return (new List<string>(), null);
            var userIds = await db.UserRoles.Where(ur => ur.RoleId == roleId).Select(ur => ur.UserId).ToListAsync();
            return (userIds, roleId);
        }

        private static async Task<HashSet<string>> SuperAdminNamesAsync(IServiceProvider services)
        {
            var db = services.GetRequiredService<AppDbContext>();
            var (ids, _) = await ProtectedIdsAsync(services);
            return new HashSet<string>(await db.Users.Where(u => ids.Contains(u.Id)).Select(u => u.UserName).ToListAsync(), StringComparer.OrdinalIgnoreCase);
        }
    }
}
