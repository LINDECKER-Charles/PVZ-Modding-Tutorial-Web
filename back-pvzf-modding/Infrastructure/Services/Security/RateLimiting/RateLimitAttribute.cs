using Microsoft.AspNetCore.Mvc;

namespace BoilerplateJWT.Infrastructure.Services.Security.RateLimiting
{
    public class RateLimitAttribute : TypeFilterAttribute
    {
        public RateLimitAttribute(int maxRequests, int minutes)
            : base(typeof(RateLimitFilter))
        {
            Arguments = new object[]
            {
                maxRequests,
                TimeSpan.FromMinutes(minutes)
            };
        }
    }
}
