using Microsoft.EntityFrameworkCore;
using TradeLink.Models;

namespace TradeLink.Data;

// rows that are added to the database when the migration runs
public static class SeedData
{
    public static void Apply(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Trade>().HasData(
            new Trade { Id = 1, Name = "Plumber" },
            new Trade { Id = 2, Name = "Electrician" },
            new Trade { Id = 3, Name = "Carpenter" },
            new Trade { Id = 4, Name = "Painter" },
            new Trade { Id = 5, Name = "Mason" },
            new Trade { Id = 6, Name = "Welder" }
        );

        // the 16 cities of NCR plus Pateros (the only municipality)
        modelBuilder.Entity<City>().HasData(
            new City { Id = 1, Name = "Caloocan" },
            new City { Id = 2, Name = "Las Piñas" },
            new City { Id = 3, Name = "Makati" },
            new City { Id = 4, Name = "Malabon" },
            new City { Id = 5, Name = "Mandaluyong" },
            new City { Id = 6, Name = "Manila" },
            new City { Id = 7, Name = "Marikina" },
            new City { Id = 8, Name = "Muntinlupa" },
            new City { Id = 9, Name = "Navotas" },
            new City { Id = 10, Name = "Parañaque" },
            new City { Id = 11, Name = "Pasay" },
            new City { Id = 12, Name = "Pasig" },
            new City { Id = 13, Name = "Pateros" },
            new City { Id = 14, Name = "Quezon City" },
            new City { Id = 15, Name = "San Juan" },
            new City { Id = 16, Name = "Taguig" },
            new City { Id = 17, Name = "Valenzuela" }
        );
    }
}
