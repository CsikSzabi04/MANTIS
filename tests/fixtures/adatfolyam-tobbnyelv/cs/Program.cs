using System.Runtime.Serialization.Formatters.Binary;
var app = WebApplication.CreateBuilder(args).Build();
app.MapGet("/item", (string q, AppDb db) => db.Database.ExecuteSqlRaw("DELETE FROM Items WHERE Name = '" + q + "'")); // RES: sql.injection
app.MapGet("/safe", (int n, AppDb db) => db.Database.ExecuteSqlRaw("DELETE FROM Items WHERE Id = " + n));
app.MapPost("/load", (HttpRequest request) =>
{
    var bf = new BinaryFormatter();
    var obj = bf.Deserialize(request.Body); // RES: inj.deserialize
    return Results.Ok();
});
app.Run();
