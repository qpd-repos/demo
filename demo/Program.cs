using LinqToDB;
using LinqToDB.Async;
using LinqToDB.Data;
using LinqToDB.Extensions.DependencyInjection;
using LinqToDB.Mapping;
using Microsoft.Extensions.DependencyInjection;
using System.Text.Json;
using System.Text.Json.Serialization;

var services = new ServiceCollection();

const string connectionString = "Host=localhost;Port=5434;Database=test;Username=postgres;Password=password";

services.AddLinqToDBContext<DbConnection>((provider, options) =>
    options
        .UsePostgreSQL(connectionString)
        .UseMappingSchema(DbConnection.Schema()));

await using var serviceProvider = services.BuildServiceProvider();
await using var db = serviceProvider.GetRequiredService<DbConnection>();

await db.ExecuteAsync(@"
    CREATE TABLE IF NOT EXISTS public.test (
        id SERIAL PRIMARY KEY,
        complex_type JSONB NOT NULL
    )");


await db.Table.InsertAsync(() => new Table
{
    Id = 1,
    ComplexType = new ComplexType
    {
        Id = 2,
    }
});

var inserted = await db.Table.FirstAsync();
Console.WriteLine($"Id={inserted?.Id}, ComplexType.Id={inserted?.ComplexType.Id}");
Console.WriteLine("Record inserted successfully.");

public sealed class Table
{
    public required int Id { get; init; }
    public required ComplexType ComplexType { get; init; }
}

public sealed record ComplexType
{
    public required int Id { get; init; }
}

public static class DatabaseConfig
{
    public static void Mapping(this EntityMappingBuilder<Table> builder)
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };
        options.Converters.Add(new JsonStringEnumConverter(namingPolicy: JsonNamingPolicy.CamelCase));

        builder.HasTableName("test")
               .HasSchemaName("public")
               .HasPrimaryKey(x => x.Id)
               .Property(x => x.Id)
                 .HasColumnName("id");

        builder.Property(x => x.ComplexType)
               .HasColumnName("complex_type")
               .HasDbType("jsonb")
               .HasConversionFunc(
                   obj => JsonSerializer.Serialize(obj, options),
                   json => JsonSerializer.Deserialize<ComplexType>(json, options)!);
    }
}

public class DbConnection : DataConnection
{
    public DbConnection(DataOptions<DbConnection> options)
        : base(options.Options)
    {
        (this as IDataContext).CloseAfterUse = true;
    }

    public static MappingSchema Schema()
    {
        var myFluentMappings = new MappingSchema();
        var builder = new FluentMappingBuilder(myFluentMappings);

        builder
            .Entity<Table>()
            .Mapping();

        builder.Build();

        return myFluentMappings;
    }

    public ITable<Table> Table => this.GetTable<Table>();
}