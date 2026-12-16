using lb5_SportNews.Models;
using lb5_SportNews.Repository;
using Microsoft.Extensions.Caching.Distributed;
using System.Globalization;
using System.Text.Json;

namespace lb5_SportNews.Service
{
    public class TodoService : ITodoService
    {
        private const string GetAllSportNewsCacheKey = "GET_ALL_SPORTNEWS";
        private readonly ITodoRepository _repository;
        private readonly IDistributedCache _cache;
        public TodoService(ITodoRepository repository, IDistributedCache cache)
        {
            _repository = repository;
            _cache = cache;
        }

        public async Task<IEnumerable<Todo_SportNews>> GetAllAsync()
        {
            var cacheKey = GetAllSportNewsCacheKey;
            List<Todo_SportNews> sportNews;
            var cachedData = await _cache.GetStringAsync(cacheKey);
            if (!string.IsNullOrEmpty(cachedData))
            {
                // Deserialize JSON string back to List<Product>.
                sportNews = JsonSerializer.Deserialize<List<Todo_SportNews>>(cachedData) ?? new List<Todo_SportNews>();
            }
            else
            {
                sportNews = (List<Todo_SportNews>)await _repository.GetAllAsync();
                if (sportNews != null)
                {
                    // Serialize the product list to a JSON string.
                    var serializedData = JsonSerializer.Serialize(sportNews);
                    // Define cache options (using sliding expiration).
                    var cacheOptions = new DistributedCacheEntryOptions()
                        .SetSlidingExpiration(TimeSpan.FromMinutes(5));
                    // Store the serialized data in Redis.
                    await _cache.SetStringAsync(cacheKey, serializedData, cacheOptions);
                }
            }
            return sportNews ?? Enumerable.Empty<Todo_SportNews>();
        }
        private async Task<string> GetCurrentVersionAsync()
        {
            return await _cache.GetStringAsync("filters:version") ?? "1";
        }

        private async Task IncrementVersionAsync()
        {
            var current = int.Parse(await GetCurrentVersionAsync());
            var newVersion = (current + 1).ToString();

            // Версия живёт 24 часа (на случай, если редко меняется)
            await _cache.SetStringAsync("filters:version", newVersion,
                new DistributedCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(24)
                });
        }
        public async Task<IEnumerable<Todo_SportNews>> UseFilters(FiltersDTO filter)
        {
            var version = await GetCurrentVersionAsync();
            var cacheKey = $"news:filter:v{version}:{GenerateFilterKey(filter)}";

            var cachedData = await _cache.GetStringAsync(cacheKey);
            if (!string.IsNullOrEmpty(cachedData))
            {
                return JsonSerializer.Deserialize<List<Todo_SportNews>>(cachedData) ?? new List<Todo_SportNews>();
            }

            var result = await _repository.GetFilteredAsync(filter);
            if (result != null && result.Any())
            {
                var serializedData = JsonSerializer.Serialize(result);
                await _cache.SetStringAsync(cacheKey, serializedData, new DistributedCacheEntryOptions
                {
                    SlidingExpiration = TimeSpan.FromMinutes(5)
                });
            }

            return result ?? Enumerable.Empty<Todo_SportNews>();
        }
        private static string GenerateFilterKey(FiltersDTO filter)
        {
            var keyParts = new List<string>();

            if (!string.IsNullOrEmpty(filter.SportType))
                keyParts.Add($"sport:{filter.SportType.ToLower()}");

            if (!string.IsNullOrEmpty(filter.Author))
                keyParts.Add($"author:{filter.Author}");

            if (!string.IsNullOrEmpty(filter.Source))
                keyParts.Add($"source:{filter.Source}");

            // если есть точная дата, остальные даты не учитываем
            if (filter.DateIs.HasValue)
            {
                keyParts.Add($"dateis:{filter.DateIs.Value:yyyyMMdd}");
            }
            else
            {
                // Только если DateIs == null, проверяем DateFrom и DateTo
                if (filter.DateFrom.HasValue)
                    keyParts.Add($"from:{filter.DateFrom.Value:yyyyMMdd}");

                if (filter.DateTo.HasValue)
                    keyParts.Add($"to:{filter.DateTo.Value:yyyyMMdd}");
            }

            // Если нет ни одного фильтра — ключ для "всех"
            if (keyParts.Count == 0)
                return "news:filter:all";

            return $"news:filter:{string.Join("|", keyParts)}";
        }

        public async Task<Todo_SportNews?> GetByIdAsync(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) { return null; }
            var cacheKey = $"Sport_newss_{id}";
            Todo_SportNews? sportNews;

            var cachedData = await _cache.GetStringAsync(cacheKey);
            if (!string.IsNullOrEmpty(cachedData))
            {
                sportNews = JsonSerializer.Deserialize<Todo_SportNews>(cachedData);
            }
            else
            {
                sportNews = await _repository.GetByIdAsync(id);
                if (sportNews != null)
                {
                    var serializedData = JsonSerializer.Serialize(sportNews);
                    await _cache.SetStringAsync(cacheKey, serializedData, new DistributedCacheEntryOptions
                    {
                        SlidingExpiration = TimeSpan.FromMinutes(5)
                    });
                }
            }
            return sportNews;
        }

        public async Task<Todo_SportNews?> AddAsync(Todo_SportNews SportNew)
        {

            CheckSportNews(SportNew);


            var allist = await _repository.GetAllAsync();
            foreach (var item in allist)
            {
                if (item.Title == SportNew.Title && item.Discription == SportNew.Discription ||
                    item.Title == SportNew.Title && item.SportType == SportNew.SportType ||
                    item.SportType == SportNew.SportType && item.Discription == SportNew.Discription)
                {
                    throw new ArgumentException("Нельзя повторы!");
                }
            }

            var added = await _repository.AddAsync(SportNew);

            await _cache.RemoveAsync(GetAllSportNewsCacheKey);
            await IncrementVersionAsync();

            return added;
        }


        public async Task<Todo_SportNews?> UpdateAsync(string id, Todo_SportNews SportNew)
        {
            CheckSportNews(SportNew);

            var allist = await _repository.GetAllAsync();
            foreach (var item in allist)
            {
                if (item.Id == SportNew.Id) continue;

                if (item.Title == SportNew.Title && item.Discription == SportNew.Discription ||
                    item.Title == SportNew.Title && item.SportType == SportNew.SportType ||
                    item.SportType == SportNew.SportType && item.Discription == SportNew.Discription)
                {
                    throw new ArgumentException("Нельзя повторы!");
                }
            }
            var updated = await _repository.UpdateAsync(id, SportNew);

            // 3. Инвалидируем ВЕСЬ кэш (потому что изменились данные)
            var cacheKey = $"Sport_newss_{id}";
            var serializedData = JsonSerializer.Serialize(SportNew);
            await _cache.SetStringAsync(cacheKey, serializedData, new DistributedCacheEntryOptions
            {
                SlidingExpiration = TimeSpan.FromMinutes(5)
            });
            await _cache.RemoveAsync(GetAllSportNewsCacheKey);
            await IncrementVersionAsync();

            return updated;
        }


        public async Task<bool> DeleteAsync(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) { throw new ArgumentException($"ID должен быть положительным числом. Получено: {id}"); }
            var delete = await _repository.DeleteAsync(id);
            if (delete)
            {
                var cacheKey = $"Sport_newss_{id}";
                await _cache.RemoveAsync(cacheKey);
                await _cache.RemoveAsync(GetAllSportNewsCacheKey);
                await IncrementVersionAsync();
                return true;
            }
            throw new KeyNotFoundException($"Запись с ID {id} не найдена");
        }

        public async Task InvalidateCacheForNewsAsync(string newsId)
        {
            await _cache.RemoveAsync($"Sport_newss_{newsId}");
            await _cache.RemoveAsync(GetAllSportNewsCacheKey);
            await IncrementVersionAsync();
        }
        public static void printhello()
        {
            string s = "hello";
        }
        private static void CheckSportNews(Todo_SportNews SportNew)
        {
            // Проверка на null самого объекта
            if (SportNew == null) throw new ArgumentNullException(nameof(SportNew), "Объект новости не может быть null");

            // Проверка Title
            if (string.IsNullOrWhiteSpace(SportNew.Title)) throw new ArgumentException("Заголовок не может быть пустым или состоять из пробелов");

            // Проверка Discription
            if (string.IsNullOrWhiteSpace(SportNew.Discription)) throw new ArgumentException("Описание не может быть пустым или состоять из пробелов");

            // Проверка SportType
            if (string.IsNullOrWhiteSpace(SportNew.SportType)) throw new ArgumentException("Вид спорта не может быть пустым");

            // Проверка Author
            if (string.IsNullOrWhiteSpace(SportNew.Author)) throw new ArgumentException("Автор не может быть пустым");

            // Проверка Source
            if (string.IsNullOrWhiteSpace(SportNew.Source)) throw new ArgumentException("Источник не может быть пустым");

            // ПРОВЕРКА ДАТЫ НА НАЛИЧИЕ ВСЕХ КОМПОНЕНТОВ
            if (SportNew.Date == default || SportNew.Date == DateTime.MinValue) throw new ArgumentException("Дата должна быть указана");

            string requiredFormat = "yyyy-MM-dd HH:mm:ss";
            // Создаем "чистую" дату без миллисекунд
            DateTime cleanDate = new DateTime(
                SportNew.Date.Year,
                SportNew.Date.Month,
                SportNew.Date.Day,
                SportNew.Date.Hour,
                SportNew.Date.Minute,
                SportNew.Date.Second
            );

            // проверка, что исходная дата не содержит лишних компонентов
            if (SportNew.Date != cleanDate) throw new ArgumentException("Дата содержит лишние компоненты");

            // проверка, что строковое представление соответствует формату
            string dateString = cleanDate.ToString(requiredFormat);
            if (!DateTime.TryParseExact(dateString, requiredFormat,
                CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            {
                throw new ArgumentException($"Дата должна быть в формате {requiredFormat}");
            }

            SportNew.Date = cleanDate;

        }
    }
}
