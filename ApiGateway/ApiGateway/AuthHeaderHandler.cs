using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace ApiGateway
{
    public class AuthHeaderHandler : DelegatingHandler
    {
        private readonly ILogger<AuthHeaderHandler> _logger;

        public AuthHeaderHandler(ILogger<AuthHeaderHandler> logger)
        {
            _logger = logger;
        }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            // Проверяем наличие заголовка Authorization
            if (request.Headers.Contains("Authorization"))
            {
                var authHeader = request.Headers.GetValues("Authorization").FirstOrDefault();
                _logger.LogInformation("✅ Forwarding Authorization header: {AuthHeader}...", authHeader?.Substring(0, Math.Min(30, authHeader?.Length ?? 0)));
            }
            else
            {
                _logger.LogWarning("⚠️ No Authorization header for {Request}", request.RequestUri);
            }

            return await base.SendAsync(request, cancellationToken);
        }
    }
}