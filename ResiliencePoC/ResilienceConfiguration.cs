
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Polly;
using Polly.Fallback;

namespace ResiliencePoC
{
    public static class ResilienceConfiguration
    {
        /// <summary>
        /// Configura un HttpClient con estrategias de resiliencia completas usando Polly
        /// </summary>
        public static IServiceCollection AddResilient(this IServiceCollection services)
        {
            services.AddHttpClient("ResilientClient", client =>
            {
                client.BaseAddress = new Uri("https://jsonplaceholder.typicode.com/");
            })
            .AddResilienceHandler("CustomPipeline", builder =>
            {
                // 1. Fallback (Plan B): Si todo falla, devuelve esto en lugar de romper la app.
                builder.AddFallback(new FallbackStrategyOptions<HttpResponseMessage>
                {
                    FallbackAction = args =>
                    {
                        Console.WriteLine("--> [FALLBACK] Se ejecutó el plan B. Devolviendo datos por defecto.");
                        var fallbackResponse = new HttpResponseMessage(System.Net.HttpStatusCode.OK)
                        {
                            Content = new StringContent("{ 'mensaje': 'Datos cacheados o por defecto' }")
                        };
                        return ValueTask.FromResult(Outcome.FromResult(fallbackResponse));
                    }
                });

                // 2. Circuit Breaker (Cortocircuito): Si el 50% de las peticiones fallan, corta la conexión por 10 segundos.
                builder.AddCircuitBreaker(new HttpCircuitBreakerStrategyOptions
                {
                    FailureRatio = 0.5,
                    SamplingDuration = TimeSpan.FromSeconds(10),
                    BreakDuration = TimeSpan.FromSeconds(10),
                    OnOpened = args =>
                    {
                        Console.WriteLine($"--> [CIRCUIT BREAKER ABIERTO] El servicio está caído. Bloqueando peticiones por {args.BreakDuration.TotalSeconds} seg.");
                        return default;
                    }
                });

                // 3. Retry (Reintento con Jitter): Reintenta hasta 3 veces, con tiempo de espera exponencial y aleatoriedad.
                builder.AddRetry(new HttpRetryStrategyOptions
                {
                    MaxRetryAttempts = 3,
                    BackoffType = DelayBackoffType.Exponential,
                    UseJitter = true, // Esto añade un tiempo aleatorio para evitar la "estampida"
                    OnRetry = args =>
                    {
                        Console.WriteLine($"--> [REINTENTO] Intento {args.AttemptNumber} tras un error. Esperando {args.RetryDelay.TotalSeconds} seg...");
                        return default;
                    }
                });

                // 4. Timeout (Tiempo de espera): Ninguna petición individual debe tardar más de 3 segundos.
                builder.AddTimeout(new HttpTimeoutStrategyOptions
                {
                    Timeout = TimeSpan.FromSeconds(3)
                });
            });

            return services;
        }
    }
}
