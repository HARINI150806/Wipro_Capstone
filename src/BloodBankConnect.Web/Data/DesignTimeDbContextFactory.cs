using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace BloodBankConnect.Web.Data;

/// <summary>
/// Allows EF Core tooling to scaffold migrations at design time without booting the full web host.
/// </summary>
public class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<BloodBankDbContext>
{
    public BloodBankDbContext CreateDbContext(string[] args)
    {
        var configuration = new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("appsettings.json", optional: true)
            .Build();

        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? "Server=localhost\\SQLEXPRESS;Database=BloodBankConnectDb;Trusted_Connection=True;TrustServerCertificate=True;";

        var optionsBuilder = new DbContextOptionsBuilder<BloodBankDbContext>();
        optionsBuilder.UseSqlServer(connectionString);

        return new BloodBankDbContext(optionsBuilder.Options);
    }
}
