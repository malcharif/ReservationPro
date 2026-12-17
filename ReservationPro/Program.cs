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
                    services.AddHostedService<ParserTimedHostedService>();
                });
    }
}
