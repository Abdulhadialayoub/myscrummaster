using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace MSM.DAL.Concrete;

public sealed class MsmDbContextFactory : IDesignTimeDbContextFactory<MsmDbContext>
{
    private const string DefaultDesignTimeConnection =
        "Host=localhost;Port=5432;Database=msm_brain;Username=msm;Password=REDACTED";

    public MsmDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("MSM_DESIGN_TIME_POSTGRES");
        if (string.IsNullOrWhiteSpace(connectionString))
            connectionString = DefaultDesignTimeConnection;

        var optionsBuilder = new DbContextOptionsBuilder<MsmDbContext>();
        optionsBuilder.UseNpgsql(connectionString, npgsql => npgsql.UseVector());

        return new MsmDbContext(optionsBuilder.Options);
    }
}
