using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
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
            services.AddControllersWithViews();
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

            // Session
            services.AddSession(options =>
            {
                options.IdleTimeout = TimeSpan.FromMinutes(30);
                options.Cookie.HttpOnly = true;
            });
        }

        // This method gets called by the runtime. Use this method to configure the HTTP request pipeline.
        public void Configure(IApplicationBuilder app, IWebHostEnvironment env)
        {
            app.UseAuthentication();

            // SECURITY: never show the developer exception page (stack traces,
            // connection info) outside Development.
            if (env.IsDevelopment())
            {
                app.UseDeveloperExceptionPage();
            }
            else
            {
                app.UseExceptionHandler("/Home/Error");
            }
            app.UseStaticFiles();

            app.UseRouting();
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
