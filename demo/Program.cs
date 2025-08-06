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
        complex_type JSONB NOT NULL,
        enum_value VARCHAR(128)
    )");

await TestEnum(EnumValue.Admin);

async Task InsertTest()
{
    await db.Table.InsertAsync(() => new Table
    {
        Id = 1,
        ComplexType = new ComplexType
        {
            Id = 2,
        },
        EnumValue = EnumValue.Admin
    });

    var inserted = await db.Table.FirstAsync();
    Console.WriteLine($"Id={inserted?.Id}, ComplexType.Id={inserted?.ComplexType.Id}");
    Console.WriteLine("Record inserted successfully.");
}

async Task TestEnum(EnumValue? value)
{
    var query = db.Table.AsQueryable();

    if (value.HasValue)
        query = query.Where(t => t.EnumValue == value.Value);

    await query.CountAsync();
}

public sealed class Table
{
    public required int Id { get; init; }

    public required ComplexType ComplexType { get; init; }

    public required EnumValue EnumValue { get; init; }
}

public sealed class ComplexType
{
    public required int Id { get; init; }
}

public enum EnumValue
{
    Admin,
    User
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

        builder.Property(x => x.EnumValue).HasColumnName("enum_value").HasDataType(DataType.VarChar)
            .HasConversion(
                v => v.ToCamelCase(),
                v => Enum.Parse<EnumValue>(v, true)
            );

        builder.Property(x => x.ComplexType)
               .HasColumnName("complex_type")
               .HasDbType("jsonb")
               .HasConversionFunc(
                   obj => JsonSerializer.Serialize(obj, options),
                   json => JsonSerializer.Deserialize<ComplexType>(json, options)!);
    }

    public static string ToCamelCase<T>(this T status) where T : Enum
    {
        return char.ToLower(status.ToString()[0]) + status.ToString()[1..];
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