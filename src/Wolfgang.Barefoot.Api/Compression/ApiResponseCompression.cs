using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Wolfgang.Barefoot.Api.Compression;

/// <summary>
/// The API's response compression (ADR 0012 §6): a data response is compressed with Brotli or gzip
/// when the caller asks for it, over HTTPS too; an authentication endpoint, marked by
/// <see cref="WithoutResponseCompression{TBuilder}"/>, never is (BREACH; ADR 0005).
/// </summary>
internal static class ApiResponseCompression
{
    /// <summary>The media type of a problem detail, which the framework does not compress by default.</summary>
    internal const string ProblemMediaType = "application/problem+json";



    /// <summary>
    /// Adds Brotli and gzip for the default media types and problem details, and the provider that
    /// leaves an endpoint marked by <see cref="WithoutResponseCompression{TBuilder}"/> uncompressed.
    /// </summary>
    /// <param name="services">The services of the host.</param>
    public static IServiceCollection AddApiResponseCompression(this IServiceCollection services)
    {
        services.AddResponseCompression
        (
            options =>
            {
                // The API is only reached over HTTPS, so without this nothing would be compressed. It is
                // what makes BREACH possible, and why the authentication endpoints opt out.
                options.EnableForHttps = true;
                options.Providers.Add<BrotliCompressionProvider>();
                options.Providers.Add<GzipCompressionProvider>();
                options.MimeTypes = [.. ResponseCompressionDefaults.MimeTypes, ProblemMediaType];
            }
        );

        services.Replace(ServiceDescriptor.Singleton<IResponseCompressionProvider, EndpointAwareCompressionProvider>());

        return services;
    }



    /// <summary>
    /// Marks the endpoint as an authentication endpoint, whose response is never compressed (BREACH).
    /// </summary>
    /// <param name="builder">The endpoint or group.</param>
    public static TBuilder WithoutResponseCompression<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder
    {
        return builder.WithMetadata(NoResponseCompression.Instance);
    }



    /// <summary>The metadata that marks an endpoint whose response is never compressed.</summary>
    internal sealed class NoResponseCompression
    {
        public static readonly NoResponseCompression Instance = new();



        private NoResponseCompression()
        {
        }
    }



    /// <summary>
    /// The framework's provider, except that it does not take up a request whose endpoint is marked by
    /// <see cref="NoResponseCompression"/>. The endpoint is chosen before any middleware the host
    /// adds runs, and the choice is made when the request arrives, so an exception handler that later
    /// forgets the endpoint cannot bring compression back.
    /// </summary>
    internal sealed class EndpointAwareCompressionProvider : IResponseCompressionProvider
    {
        private readonly ResponseCompressionProvider _framework;



        public EndpointAwareCompressionProvider(IServiceProvider services, IOptions<ResponseCompressionOptions> options)
        {
            _framework = new ResponseCompressionProvider(services, options);
        }



        /// <inheritdoc />
        public bool CheckRequestAcceptsCompression(HttpContext context)
        {
            return context.GetEndpoint()?.Metadata.GetMetadata<NoResponseCompression>() is null
                && _framework.CheckRequestAcceptsCompression(context);
        }



        /// <inheritdoc />
        public ICompressionProvider? GetCompressionProvider(HttpContext context) => _framework.GetCompressionProvider(context);



        /// <inheritdoc />
        public bool ShouldCompressResponse(HttpContext context) => _framework.ShouldCompressResponse(context);
    }
}
