using System.Net.Http.Json;
using lb5_SportNews.Models;
using MongoDB.Driver;
using Xunit;

namespace TestProject1
{
    public class NewsApiTests : IDisposable
    {
        private readonly HttpClient _client;
        private readonly string _userId = "6a04f787b676999dc9592811";
        private bool _disposed;

        public NewsApiTests()
        {
            // Подключаемся к API, который уже запущен в Docker
            _client = new HttpClient();
            _client.BaseAddress = new Uri("http://localhost:7013");
            _client.Timeout = TimeSpan.FromMinutes(30); // Для больших тестов
        }

        [Fact]
        public async Task Add100NewsItems_ShouldAddAllToDatabase()
        {
            // Act
            for (int i = 0; i < 300; i++)
            {
                var news = CreateNews(i);
                var response = await _client.PostAsJsonAsync($"/api/SportsNews/{_userId}", news);

                if (!response.IsSuccessStatusCode)
                {
                    var error = await response.Content.ReadAsStringAsync();
                    Console.WriteLine($"Error on item {i}: {error}");
                    throw new HttpRequestException($"Failed: {response.StatusCode} - {error}");
                }

                response.EnsureSuccessStatusCode();
            }

            // Assert
            // Проверяем через API, а не напрямую в MongoDB
            var getResponse = await _client.GetAsync("api/SportsNews");
            getResponse.EnsureSuccessStatusCode();

            var newsList = await getResponse.Content.ReadFromJsonAsync<List<Todo_SportNews>>();
            Assert.True(newsList?.Count >= 100, $"Expected at least 100, got {newsList?.Count}");

            Console.WriteLine($"Successfully added 100 news items");
        }

        [Fact]
        public async Task Add100000NewsItems_ShouldAddAllToDatabase()
        {
            // Act
            for (int i = 0; i < 100_000; i++)
            {
                var news = CreateBulkNews(i);
                var response = await _client.PostAsJsonAsync($"/api/SportsNews/{_userId}", news);

                if (!response.IsSuccessStatusCode)
                {
                    var error = await response.Content.ReadAsStringAsync();
                    Console.WriteLine($"Error on item {i}: {error}");
                    throw new HttpRequestException($"Failed: {response.StatusCode} - {error}");
                }

                // Каждые 10000 записей выводим прогресс
                if (i % 10000 == 0)
                {
                    Console.WriteLine($"Added {i} news items...");
                }

                response.EnsureSuccessStatusCode();
            }

            // Assert
            var allNews = await GetDatabaseCount();
            Assert.True(allNews >= 100_000, $"Expected at least 100000, but got {allNews}");

            Console.WriteLine($"Successfully added 100000 news items. Total in DB: {allNews}");
        }

        [Fact]
        public async Task DeleteAllNews_ShouldRemoveAllItemsExceptProtected()
        {
            // Защищенные ID - не удалять
            var protectedIds = new HashSet<string>
            {
                "6a01d9060064d9c87b7c2907",
                "6a01d9060064d9c87b7c2908",
                "6a01d9060064d9c87b7c2909",
                "6a01d9060064d9c87b7c290a",
                "6a01d9060064d9c87b7c290b",
                "6a01d9060064d9c87b7c290c",
                "6a01d9060064d9c87b7c290d",
                "6a01d9060064d9c87b7c290e",
                "6a01d9060064d9c87b7c290f",
                "6a01d9060064d9c87b7c2910"
            };

            int deletedCount = 0;
            int maxIterations = 120;
            int iteration = 0;

            while (iteration < maxIterations)
            {
                var currentNews = await _client.GetFromJsonAsync<List<Todo_SportNews>>("/api/SportsNews");

                if (currentNews == null || currentNews.Count==0)
                    break;

                foreach (var news in currentNews)
                {
                    if (news.Id != null && protectedIds.Contains(news.Id))
                    {
                        Console.WriteLine($"Skipping protected news: {news.Id} - {news.Title}");
                        continue;
                    }

                    var deleteResponse = await _client.DeleteAsync($"/api/SportsNews/{news.Id}");
                    if (deleteResponse.IsSuccessStatusCode)
                    {
                        deletedCount++;
                    }
                }
                iteration++;
            }

            // Assert
            var afterDelete = await _client.GetFromJsonAsync<List<Todo_SportNews>>("/api/SportsNews");

            // Защищенные записи должны остаться
            if (afterDelete != null)
            {
                foreach (var news in afterDelete)
                {
                    Assert.NotNull(news.Id);
                    Assert.Contains(news.Id!, protectedIds);
                    Console.WriteLine($"Remaining protected: {news.Id} - {news.Title}");
                }
            }

            Assert.True(deletedCount > 0, "No news were deleted");
            Console.WriteLine($"Deleted {deletedCount} news items. Protected items remain: {afterDelete?.Count ?? 0}");
        }

        private static object CreateNews(int index) => new
        {
            Title = $"Test {index}",
            Discription = $"Description {index}",
            SportType = "Football",
            Author = "Tester",
            Source = "API Test",
            Date = DateTime.Now.ToString("yyyy-MM-dd")
        };

        private static object CreateBulkNews(int index) => new
        {
            Title = $"Bulk News {index}",
            Discription = $"Description {index}",
            SportType = "Football",
            Author = $"Author{index % 100}",
            Source = "Bulk Test",
            Date = DateTime.Now.ToString("yyyy-MM-dd")
        };

        private static async Task<long> GetDatabaseCount()
        {
            var mongoClient = new MongoClient("mongodb://localhost:27017");
            var database = mongoClient.GetDatabase("SportsNews5DB");
            var collection = database.GetCollection<SportNewsDatabase>("Line5News");
            return await collection.CountDocumentsAsync(_ => true);
        }

        public void Dispose()
        {
            if (!_disposed)
            {
                _client?.Dispose();
                _disposed = true;
            }
            GC.SuppressFinalize(this);
        }
    }
}