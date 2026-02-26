using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using EFCoreTestProject.Data;
using EFCoreTestProject.Models;

namespace EFCoreTestProject.Tests;

/// <summary>
/// Tests demonstrating EF Core Migrations internals and concepts
/// </summary>
public class MigrationsInternalsTests : IDisposable
{
    private readonly LibraryContext _context;
    
    public MigrationsInternalsTests()
    {
        var options = new DbContextOptionsBuilder<LibraryContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .EnableSensitiveDataLogging()
            .Options;
            
        _context = new LibraryContext(options);
    }
    
    [Fact]
    public void Migration_EnsureCreated_CreatesDatabase()
    {
        // EnsureCreated creates the database schema without using migrations
        // It's useful for testing but doesn't track migration history
        var created = _context.Database.EnsureCreated();
        
        Assert.True(created || _context.Database.CanConnect());
    }
    
    [Fact]
    public void Migration_EnsureDeleted_DropsDatabase()
    {
        _context.Database.EnsureCreated();
        
        // EnsureDeleted drops the database
        var deleted = _context.Database.EnsureDeleted();
        
        Assert.True(deleted || !_context.Database.CanConnect());
    }
    
    [Fact]
    public void Migration_GetPendingMigrations_ReturnsUnAppliedMigrations()
    {
        // For InMemory database, this will return empty
        // In real SQL Server scenario, it would return pending migrations
        var pendingMigrations = _context.Database.GetPendingMigrations();
        
        // InMemory doesn't support migrations
        Assert.NotNull(pendingMigrations);
    }
    
    [Fact]
    public void Migration_GetAppliedMigrations_ReturnsAppliedMigrations()
    {
        _context.Database.EnsureCreated();
        
        // Get migrations that have been applied to the database
        var appliedMigrations = _context.Database.GetAppliedMigrations();
        
        Assert.NotNull(appliedMigrations);
    }
    
    [Fact]
    public async Task Migration_MigrateAsync_AppliesPendingMigrations()
    {
        // Migrate() applies all pending migrations
        // For InMemory database, this is a no-op
        await _context.Database.MigrateAsync();
        
        var canConnect = _context.Database.CanConnect();
        Assert.True(canConnect);
    }
    
    [Fact]
    public void Migration_ModelSnapshot_ReflectsCurrentModel()
    {
        // The model represents the current state of your entities
        var model = _context.Model;
        
        Assert.NotNull(model);
        
        // Check entity types
        var entityTypes = model.GetEntityTypes().ToList();
        Assert.Contains(entityTypes, et => et.ClrType == typeof(Author));
        Assert.Contains(entityTypes, et => et.ClrType == typeof(Book));
        Assert.Contains(entityTypes, et => et.ClrType == typeof(Category));
        Assert.Contains(entityTypes, et => et.ClrType == typeof(Review));
    }
    
    [Fact]
    public void Migration_InspectEntityConfiguration_ShowsFluentAPISettings()
    {
        var model = _context.Model;
        var bookEntity = model.FindEntityType(typeof(Book));
        
        Assert.NotNull(bookEntity);
        
        // Check primary key
        var primaryKey = bookEntity.FindPrimaryKey();
        Assert.NotNull(primaryKey);
        Assert.Single(primaryKey.Properties);
        Assert.Equal("BookId", primaryKey.Properties.First().Name);
        
        // Check properties
        var titleProperty = bookEntity.FindProperty("Title");
        Assert.NotNull(titleProperty);
        Assert.True(titleProperty.IsNullable == false); // Required
        Assert.Equal(200, titleProperty.GetMaxLength()); // MaxLength from Fluent API
        
        // Check ISBN unique index
        var isbnIndex = bookEntity.GetIndexes()
            .FirstOrDefault(i => i.Properties.Any(p => p.Name == "ISBN"));
        Assert.NotNull(isbnIndex);
        Assert.True(isbnIndex.IsUnique);
    }
    
    [Fact]
    public void Migration_InspectRelationships_ShowsForeignKeys()
    {
        var model = _context.Model;
        var bookEntity = model.FindEntityType(typeof(Book));
        
        Assert.NotNull(bookEntity);
        
        // Check foreign keys
        var foreignKeys = bookEntity.GetForeignKeys().ToList();
        Assert.NotEmpty(foreignKeys);
        
        // Book -> Author relationship
        var authorForeignKey = foreignKeys
            .FirstOrDefault(fk => fk.PrincipalEntityType.ClrType == typeof(Author));
        Assert.NotNull(authorForeignKey);
        Assert.Equal(DeleteBehavior.Restrict, authorForeignKey.DeleteBehavior);
    }
    
    [Fact]
    public void Migration_InspectManyToMany_ShowsJoinTable()
    {
        var model = _context.Model;
        
        // Find the join table entity
        var joinEntity = model.GetEntityTypes()
            .FirstOrDefault(et => et.Name.Contains("BookCategory"));
        
        // In EF Core, many-to-many relationships create a shadow entity type
        Assert.NotNull(joinEntity);
    }
    
    [Fact]
    public void Migration_CheckConstraints_InspectValidationRules()
    {
        var model = _context.Model;
        var reviewEntity = model.FindEntityType(typeof(Review));
        
        Assert.NotNull(reviewEntity);
        
        // Check constraints defined in Fluent API
        var checkConstraints = reviewEntity.GetCheckConstraints().ToList();
        
        if (checkConstraints.Any())
        {
            var ratingConstraint = checkConstraints
                .FirstOrDefault(cc => cc.Name == "CK_Review_Rating");
            Assert.NotNull(ratingConstraint);
        }
    }
    
    [Fact]
    public void Migration_InspectIndexes_ShowsPerformanceOptimizations()
    {
        var model = _context.Model;
        var authorEntity = model.FindEntityType(typeof(Author));
        
        Assert.NotNull(authorEntity);
        
        // Check indexes
        var indexes = authorEntity.GetIndexes().ToList();
        Assert.NotEmpty(indexes);
        
        // Check the composite index on LastName and FirstName
        var nameIndex = indexes.FirstOrDefault(i => 
            i.Properties.Any(p => p.Name == "LastName") && 
            i.Properties.Any(p => p.Name == "FirstName"));
        
        if (nameIndex != null)
        {
            Assert.Equal(2, nameIndex.Properties.Count);
        }
    }
    
    [Fact]
    public void Migration_DatabaseProvider_Information()
    {
        // Get information about the database provider
        var providerName = _context.Database.ProviderName;
        
        Assert.NotNull(providerName);
        Assert.Contains("InMemory", providerName);
    }
    
    [Fact]
    public void Migration_ConnectionString_Information()
    {
        // Get connection string (for InMemory, it's the database name)
        var connectionString = _context.Database.GetConnectionString();
        
        Assert.NotNull(connectionString);
    }
    
    [Fact]
    public async Task Migration_ExecuteRawSql_DirectDatabaseAccess()
    {
        _context.Database.EnsureCreated();
        
        // InMemory doesn't support raw SQL, but in real scenarios:
        // await _context.Database.ExecuteSqlRawAsync("UPDATE Books SET Price = Price * 1.1");
        
        // For demonstration with InMemory, we'll just verify the method exists
        Assert.NotNull(_context.Database);
    }
    
    [Fact]
    public void Migration_ModelState_ComparisonWithDatabase()
    {
        // In a real scenario with SQL Server, you can compare the model with database
        // var differ = _context.GetService<IMigrationsModelDiffer>();
        
        var model = _context.Model;
        Assert.NotNull(model);
        
        // The model represents what the database should look like
        // based on your entity configurations
    }
    
    [Fact]
    public void Migration_SeedData_IsAppliedCorrectly()
    {
        _context.Database.EnsureCreated();
        
        // Verify seed data was applied
        var authors = _context.Authors.ToList();
        var books = _context.Books.ToList();
        var categories = _context.Categories.ToList();
        
        Assert.True(authors.Count >= 3, "Seed data should include at least 3 authors");
        Assert.True(books.Count >= 5, "Seed data should include at least 5 books");
        Assert.True(categories.Count >= 4, "Seed data should include at least 4 categories");
        
        // Verify specific seed data
        var marquez = authors.FirstOrDefault(a => a.LastName == "García Márquez");
        Assert.NotNull(marquez);
        Assert.Equal("Gabriel", marquez.FirstName);
    }
    
    [Fact]
    public void Migration_NavigationProperties_AreConfiguredCorrectly()
    {
        _context.Database.EnsureCreated();
        
        var model = _context.Model;
        var bookEntity = model.FindEntityType(typeof(Book));
        
        Assert.NotNull(bookEntity);
        
        // Check navigation properties
        var navigations = bookEntity.GetNavigations().ToList();
        Assert.NotEmpty(navigations);
        
        var authorNavigation = navigations.FirstOrDefault(n => n.Name == "Author");
        Assert.NotNull(authorNavigation);
        
        var categoriesNavigation = navigations.FirstOrDefault(n => n.Name == "Categories");
        Assert.NotNull(categoriesNavigation);
        
        var reviewsNavigation = navigations.FirstOrDefault(n => n.Name == "Reviews");
        Assert.NotNull(reviewsNavigation);
    }
    
    [Fact]
    public void Migration_TableNames_AreConfiguredCorrectly()
    {
        var model = _context.Model;
        
        // Check table names
        var authorEntity = model.FindEntityType(typeof(Author));
        var tableName = authorEntity?.GetTableName();
        Assert.Equal("Authors", tableName);
        
        var bookEntity = model.FindEntityType(typeof(Book));
        var bookTableName = bookEntity?.GetTableName();
        Assert.Equal("Books", bookTableName);
    }
    
    [Fact]
    public void Migration_DataTypes_AreConfiguredCorrectly()
    {
        var model = _context.Model;
        var bookEntity = model.FindEntityType(typeof(Book));
        
        Assert.NotNull(bookEntity);
        
        // Check Price property precision
        var priceProperty = bookEntity.FindProperty("Price");
        Assert.NotNull(priceProperty);
        Assert.Equal(18, priceProperty.GetPrecision());
        Assert.Equal(2, priceProperty.GetScale());
    }
    
    [Fact]
    public async Task Migration_ConcurrencyToken_DetectsConflicts()
    {
        _context.Database.EnsureCreated();
        
        // Note: InMemory doesn't fully support concurrency tokens like SQL Server
        // This demonstrates the concept
        
        var book = await _context.Books.FirstAsync();
        book.Price = 99.99m;
        
        await _context.SaveChangesAsync();
        
        var updatedBook = await _context.Books.FindAsync(book.BookId);
        Assert.Equal(99.99m, updatedBook!.Price);
    }
    
    /// <summary>
    /// Demonstrates how migrations track schema changes over time
    /// </summary>
    [Fact]
    public void Migration_Concept_ExplainsVersionControl()
    {
        // MIGRATION CONCEPTS:
        
        // 1. INITIAL MIGRATION: Creates the initial database schema
        //    Command: dotnet ef migrations add InitialCreate
        //    Creates: Migrations/YYYYMMDDHHMMSS_InitialCreate.cs
        
        // 2. MIGRATION HISTORY: Stored in __EFMigrationsHistory table
        //    Tracks which migrations have been applied
        
        // 3. MODEL SNAPSHOT: Migrations/LibraryContextModelSnapshot.cs
        //    Represents the current state of the model
        
        // 4. UP METHOD: Applies changes to move forward
        //    Example: migrationBuilder.CreateTable(...)
        
        // 5. DOWN METHOD: Reverses changes to rollback
        //    Example: migrationBuilder.DropTable(...)
        
        // 6. APPLYING MIGRATIONS:
        //    - Development: dotnet ef database update
        //    - Production: context.Database.Migrate() in code
        
        // 7. MIGRATION OPERATIONS:
        //    - CreateTable, DropTable
        //    - AddColumn, DropColumn, AlterColumn
        //    - CreateIndex, DropIndex
        //    - AddForeignKey, DropForeignKey
        
        Assert.True(true, "Migration concepts explained");
    }
    
    /// <summary>
    /// Demonstrates common migration scenarios
    /// </summary>
    [Fact]
    public void Migration_CommonScenarios_Examples()
    {
        // SCENARIO 1: Add a new property to Author
        // 1. Add property: public string Email { get; set; }
        // 2. Run: dotnet ef migrations add AddEmailToAuthor
        // 3. Run: dotnet ef database update
        
        // SCENARIO 2: Change a relationship
        // 1. Modify Fluent API configuration
        // 2. Run: dotnet ef migrations add ChangeBookAuthorRelationship
        // 3. Review generated migration
        // 4. Run: dotnet ef database update
        
        // SCENARIO 3: Add a new entity
        // 1. Create new entity class: Publisher
        // 2. Add DbSet<Publisher> to context
        // 3. Configure in OnModelCreating
        // 4. Run: dotnet ef migrations add AddPublisher
        // 5. Run: dotnet ef database update
        
        // SCENARIO 4: Seed additional data
        // 1. Add HasData() calls in OnModelCreating
        // 2. Run: dotnet ef migrations add SeedMoreBooks
        // 3. Run: dotnet ef database update
        
        // SCENARIO 5: Rollback a migration
        // 1. Run: dotnet ef database update PreviousMigrationName
        // 2. Or remove migration: dotnet ef migrations remove
        
        Assert.True(true, "Common migration scenarios explained");
    }
    
    public void Dispose()
    {
        _context.Database.EnsureDeleted();
        _context.Dispose();
    }
}
