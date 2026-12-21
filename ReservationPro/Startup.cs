using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ReservationPro.Configuration;
using ReservationPro.Models;

namespace ReservationPro
{
    public class Startup
    {
        public Startup(IConfiguration configuration, IWebHostEnvironment env)
        {
            Configuration = configuration;
            SKBConfiguration.isProduction = env.IsProduction();
            ReservationPro.Models.SqlCompat.Configure(configuration);
        }

        public IConfiguration Configuration { get; }

        // This method gets called by the runtime. Use this method to add services to the container.
        public void ConfigureServices(IServiceCollection services)
        {
            // SECURITY: validate the antiforgery token on every POST/PUT/DELETE.
            // MVC does not do this by default; before this, only ChangePassword had
            // a token and no action validated it (CSRF on user/role management).
            services.AddControllersWithViews(options =>
            {
                options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
            });
            // AJAX calls send the token in this header (see _Layout $.ajaxSetup)
            services.AddAntiforgery(options => options.HeaderName = "RequestVerificationToken");
            // - - - - appDb connection - - - -
            // Add `AppDbContext` containing app logic and identity
            // `Add-Migration -Context AppDbContext initialAppDbContextMigration`
            // `Update-Database -Context AppDbContext`
#pragma warning disable
            if (SKBConfiguration.isWindows)
            {
                services.AddDbContext<AppDbContext>(options =>
                 options.UseSqlServer(
                     Configuration.GetConnectionString("CustomerCheckerAppDbConnection"), o => o.Apply()).UseLazyLoadingProxies());
            }
            else
            {
                //services.AddDbContext<AppDbContext>(options =>
                // options.UseNpgsql(
                //     Configuration.GetConnectionString("PostgreSQLCustomerCheckerAppDbConnection")).UseLazyLoadingProxies());
            }
#pragma warning restore

            // - - - - dataDb connection (only for json parsing) - - - -
            // Add `DataDbContext` containing data (parser models)
            // `Add-Migration -Context DataDbContext initialDataDbContextMigration`
            // `Update-Database -Context DataDbContext`
            services.AddDbContextPool<DataDbContext>(options =>
            {
                SKBAppConfiguration.InitializeDbContextOptionsBuilder(Configuration, options);
            });

            //Identity
            services.AddIdentity<ApplicationUser, ApplicationRole>(options =>
            {
                // SECURITY: lock an account for 15 minutes after 5 failed logins
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
                options.Lockout.AllowedForNewUsers = true;
                // Bank-grade password minimum (existing passwords keep working until changed)
                options.Password.RequiredLength = 8;
                options.Password.RequiredUniqueChars = 4;
            }).AddEntityFrameworkStores<AppDbContext>().AddDefaultTokenProviders();

            //Authentication
            services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = IdentityConstants.ApplicationScheme;
                options.DefaultChallengeScheme = IdentityConstants.ApplicationScheme;
                options.DefaultSignInScheme = IdentityConstants.ExternalScheme;
            });

            // App Cookie
            services.ConfigureApplicationCookie(options =>
            {
               options.Cookie.HttpOnly = true;
               //options.Cookie.SameSite = SameSiteMode.None;
               options.ExpireTimeSpan = TimeSpan.FromHours(8);
               options.LoginPath = "/Account/Login";
               // "/Account/AccessDenied"
               // options.AccessDeniedPath = "/" + Startup.accessDeniedController + "/" + Startup.accessDeniedAction;
               options.SlidingExpiration = true;
            });

            // Re-validate the auth cookie every 5 minutes so that locking a user,
            // changing roles or changing a password ends their other sessions quickly
            // (default is 30 minutes).
            services.Configure<SecurityStampValidatorOptions>(options =>
            {
                options.ValidationInterval = TimeSpan.FromMinutes(5);
            });

            // Branch staff search without logging in, as in the old version
            // (read-only search and details pages only). Set
            // SKBApp:AllowAnonymousSearch=false to require a login again.
            var allowAnonymousSearch = Configuration.GetValue("SKBApp:AllowAnonymousSearch", true);
            services.AddAuthorization(options =>
            {
                options.AddPolicy("PublicSearch", policy => policy.RequireAssertion(ctx =>
                    allowAnonymousSearch || (ctx.User?.Identity?.IsAuthenticated ?? false)));
            });

            // (AddSession removed: session state was registered but never used,
            // and UseSession was never called.)
        }

        // This method gets called by the runtime. Use this method to configure the HTTP request pipeline.
        public void Configure(IApplicationBuilder app, IWebHostEnvironment env)
        {
            // SECURITY: never show the developer exception page (stack traces,
            // connection info) outside Development.
            if (env.IsDevelopment())
            {
                app.UseDeveloperExceptionPage();
            }
            else
            {
                app.UseExceptionHandler("/Home/Error");
                app.UseHsts();
            }

            // SECURITY: basic hardening headers on every response
            app.Use(async (context, next) =>
            {
                var headers = context.Response.Headers;
                headers["X-Content-Type-Options"] = "nosniff";
                headers["X-Frame-Options"] = "SAMEORIGIN";
                headers["Referrer-Policy"] = "same-origin";
                headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
                await next();
            });
            app.UseStaticFiles();

            app.UseRouting();
            app.UseAuthentication();
            app.UseAuthorization();

            app.UseEndpoints(endpoints =>
            {
                endpoints.MapControllerRoute(
                    name: "default",
                    pattern: "{controller=Home}/{action=Index}/{id?}");
            });

            // Initialize SKB Parser
            // 1. Add content root path to skb configuration
            SKBConfiguration.ContentRootPath = env.ContentRootPath;
            // 2. Supports ANSI/Windows1256 Encoding for Arabic language in ICBS files
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        }
    }
}
