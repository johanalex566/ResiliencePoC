

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Polly;
using Polly.Fallback;
using System;
using System.Net.Http;
using System.Threading.Tasks;

namespace ResiliencePoC
{
    class Program
    {
        static async Task Main(string[] args)
        {
            var service = new OldSchoolService();
            string result = await service.GetDataAsync(args);

            //string result = await service.GetDataAsync(args);
        }
    }

    #region ResiliencePoC - Versión Antigua
    /*
    public class OldSchoolService
    {
        private readonly HttpClient _httpClient;

        public OldSchoolService()
        {
            _httpClient = new HttpClient();
        }

        public async Task<string> GetDataAsync(string[] args)
        {
            int maxRetries = 3;
            int retries = 0;
            string url = "https://jsonplaceholder.typicode.com/posts/1";

            while (retries < maxRetries)
            {
                try
                {
                    Console.WriteLine($"[Intento {retries + 1}] Solicitando datos a {url}...");
                    HttpResponseMessage response = await _httpClient.GetAsync(url);
                    response.EnsureSuccessStatusCode();

                    return await response.Content.ReadAsStringAsync();
                }
                catch (Exception ex)
                {
                    retries++;
                    Console.WriteLine($"Error: {ex.Message}");

                    if (retries >= maxRetries)
                    {
                        Console.WriteLine("Se agotaron los reintentos. Fallo total.");
                        throw;
                    }
                    Console.WriteLine("Esperando 2 segundos antes de reintentar...\n");
                    await Task.Delay(2000);
                }
            }
            return null!;
        }
    }
    */
    #endregion

    #region ResiliencePoC Modern
    public class OldSchoolService
    {
        public async Task<string> GetDataAsync(string[] args)
        {
            var serviceCollection = new ServiceCollection();

            serviceCollection.AddHttpClient("ResilientClient", client =>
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

            var serviceProvider = serviceCollection.BuildServiceProvider();
            var httpClientFactory = serviceProvider.GetRequiredService<IHttpClientFactory>();
            var client = httpClientFactory.CreateClient("ResilientClient");

            Console.WriteLine("Iniciando petición moderna...\n");

            // Hacemos la petición al endpoint (Dev Proxy interceptará esto si está corriendo)
            var response = await client.GetAsync("todos/1");
            var content = await response.Content.ReadAsStringAsync();

            Console.WriteLine($"\nResultado final: {content}");

            return content;
        }
    }
    #endregion

}