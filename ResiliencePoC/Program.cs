

using Microsoft.Extensions.DependencyInjection;
using Polly;

namespace ResiliencePoC
{
    class Program
    {
        static async Task Main(string[] args)
        {
            // var service = new OldSchoolService();
            // var service = new PollyOldStyleService();
            var service = new ModernResilientService();

            string result = await service.GetDataAsync(args);
        }
    }

    #region ResiliencePoC 
    public class OldSchoolService
    {
        private static readonly HttpClient _httpClient = new HttpClient();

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
    #endregion



    #region ResiliencePoC Polly Old Style
    public class PollyOldStyleService
    {
        private static readonly HttpClient _httpClient = new HttpClient();

        public async Task<string> GetDataAsync(string[] args)
        {
            string url = "https://jsonplaceholder.typicode.com/posts/1";
            string result = null!;

            try
            {
                var retryPolicy = Policy
                    .Handle<Exception>()
                    .WaitAndRetry(
                        retryCount: 3,
                        _ => TimeSpan.FromSeconds(2),
                        onRetry: (exception, timeSpan, retry, context) =>
                        {
                            Console.WriteLine($"[Intento {retry}] Error: {exception.Message}");
                            Console.WriteLine($"Esperando {timeSpan.TotalSeconds} segundos antes de reintentar...\n");
                        });

                retryPolicy.Execute(() =>
                {
                    Console.WriteLine($"Solicitando datos a {url}...");
                    var response = _httpClient.GetAsync(url).Result;
                    response.EnsureSuccessStatusCode();
                    result = response.Content.ReadAsStringAsync().Result;
                });

                return result;
            }
            catch (Exception)
            {
                Console.WriteLine("Se agotaron los reintentos. Fallo total.");
                throw;
            }
        }
    }
    #endregion



    #region ResiliencePoC Modern
    public class ModernResilientService
    {
        public async Task<string> GetDataAsync(string[] args)
        {
            var serviceCollection = new ServiceCollection();

            // Usa la configuración de resiliencia centralizada
            serviceCollection.AddResilient();

            var serviceProvider = serviceCollection.BuildServiceProvider();
            var httpClientFactory = serviceProvider.GetRequiredService<IHttpClientFactory>();
            var client = httpClientFactory.CreateClient("ResilientClient");

            Console.WriteLine("Iniciando petición moderna...\n");

            var response = await client.GetAsync("todos/1");
            var content = await response.Content.ReadAsStringAsync();

            Console.WriteLine($"\nResultado final: {content}");

            return content;
        }
    }
    #endregion

}