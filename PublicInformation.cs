using System.Xml.Linq;

public static class PublicInformation
{
    public static void MapPublicInformation(this WebApplication app)
    {
        foreach (var page in new[] { "sitemap", "accessibility", "privacy" })
        {
            var file = Path.Combine(app.Environment.WebRootPath, "information", page + ".html");
            app.MapGet("/" + page, () => Results.File(file, "text/html; charset=utf-8"));
        }

        app.MapGet("/sitemap.xml", (HttpRequest request, IConfiguration configuration) =>
        {
            // Production may pin its canonical origin with Site:PublicBaseUrl.
            var origin = configuration["Site:PublicBaseUrl"];
            if (string.IsNullOrWhiteSpace(origin))
                origin = $"{request.Scheme}://{request.Host}{request.PathBase}";
            if (!Uri.TryCreate(origin.TrimEnd('/') + "/", UriKind.Absolute, out var root)
                || (root.Scheme != "https" && root.Scheme != "http")
                || !string.IsNullOrEmpty(root.UserInfo) || !string.IsNullOrEmpty(root.Query)
                || !string.IsNullOrEmpty(root.Fragment))
                return Results.Problem("網站公開網址設定不正確。", statusCode: 503);

            // An explicit allowlist prevents private/member/admin URLs from leaking.
            string[] publicPaths = ["", "?help=news", "?help=courses", "?help=faq",
                "?help=downloads", "?help=assistant", "?help=contact",
                "sitemap", "accessibility", "privacy"];
            XNamespace ns = "http://www.sitemaps.org/schemas/sitemap/0.9";
            var xml = new XDocument(new XDeclaration("1.0", "utf-8", null),
                new XElement(ns + "urlset", publicPaths.Select(path =>
                    new XElement(ns + "url", new XElement(ns + "loc", new Uri(root, path).AbsoluteUri)))));
            return Results.Text(xml.ToString(), "application/xml; charset=utf-8");
        });
    }
}
