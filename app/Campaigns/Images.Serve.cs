namespace CampaignLoom.Campaigns;

public static partial class Images
{
    public static void MapImages(this WebApplication app)
    {
        app.MapGet("/image/{slug}/{name}", (string slug, string name, CampaignStore store) =>
            store.Load(slug) is { } c && Find(c, name) is { } path ? Results.File(path, Types[Path.GetExtension(path)]) : Results.NotFound());

        app.MapPost("/image/{slug}", async (string slug, HttpRequest request, CampaignStore store) =>
        {
            // Another site can't send this header without asking first, and the app never says yes.
            if (request.Headers["X-Gm-Studio"] != "1" || store.Load(slug) is not { } c) return Results.NotFound();
            if (request.ContentLength is null or > Most) return Results.BadRequest("That picture is too big. The most is 20 MB.");
            using var memory = new MemoryStream();
            await request.Body.CopyToAsync(memory);
            return Save(c, memory.ToArray()) is { } text ? Results.Text(text) : Results.BadRequest("That isn't a PNG, JPEG, GIF or WebP picture.");
        });
    }
}
