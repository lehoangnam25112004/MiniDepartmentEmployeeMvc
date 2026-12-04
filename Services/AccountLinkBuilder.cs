namespace MiniDepartmentEmployeeMvc.Services;

public class AccountLinkBuilder
{
    private readonly Uri baseUrl;

    public AccountLinkBuilder(IConfiguration configuration, IWebHostEnvironment environment)
    {
        if (!Uri.TryCreate(configuration["App:BaseUrl"], UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)
            || !string.IsNullOrEmpty(uri.UserInfo)
            || uri.AbsolutePath != "/"
            || !string.IsNullOrEmpty(uri.Query)
            || !string.IsNullOrEmpty(uri.Fragment)
            || (!environment.IsDevelopment() && uri.Scheme != Uri.UriSchemeHttps))
        {
            throw new InvalidOperationException("App:BaseUrl must be an absolute site URL; HTTPS is required outside Development.");
        }

        baseUrl = uri;
    }

    public bool IsLoopback => baseUrl.IsLoopback;

    public string Build(string relativeUrl)
    {
        if (!relativeUrl.StartsWith('/') || relativeUrl.StartsWith("//", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The account link must be a local absolute path.");
        }

        return new Uri(baseUrl, relativeUrl).AbsoluteUri;
    }
}
