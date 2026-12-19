using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ReservationPro.Parser;

namespace ReservationPro
{
    public class Program
    {
        public static void Main(string[] args)
        {
            CreateHostBuilder(args).Build().Run();
        }

        public static IHostBuilder CreateHostBuilder(string[] args) =>
            Host.CreateDefaultBuilder(args)
                .ConfigureWebHostDefaults(webBuilder =>
                {
                    webBuilder.UseStartup<Startup>();
                    //webBuilder.UseUrls("http://*:5007"); // FOR RUNNING RELEASE WHEN ALREADY PUBLISHED https://stackoverflow.com/a/38755634/10830091 + https://stackoverflow.com/a/56109687/10830091 + 
                }).ConfigureServices(services =>
                {
                    // a failing background job must never stop the web application
                    services.Configure<HostOptions>(o => o.BackgroundServiceExceptionBehavior = BackgroundServiceExceptionBehavior.Ignore);
                    services.AddHostedService<ParserTimedHostedService>();
                    // admin jobs (decision file upload, scan all files, full re-match)
                    services.AddSingleton<DecisionJobQueue>();
                    services.AddHostedService<DecisionJobService>();
                    // fills normalized search columns for rows imported before Dec 2026
                    services.AddHostedService<ReservationPro.Search.SearchIndexBackfillService>();
                    // Darsoft super admin: created from configuration, hidden from and protected against other admins
                    services.AddHostedService<ReservationPro.Security.SuperAdminSeeder>();
                    services.Configure<Microsoft.AspNetCore.Mvc.MvcOptions>(o => o.Filters.Add(new ReservationPro.Security.SuperAdminProtectionFilter()));
                });
    }
}
