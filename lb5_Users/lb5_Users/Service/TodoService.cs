using lb5_Users.Models;
using lb5_Users.Repository;
using Microsoft.Extensions.Caching.Distributed;
using System.Globalization;
using System.Text.Json;

namespace lb5_Users.Service
{
    public class TodoService : ITodoService
    {
        private const string GetAllUsersCacheKey = "GET_ALL_USERS";
        private readonly ITodoRepository _repository;
        private readonly IDistributedCache _cache;
        public TodoService(ITodoRepository repository, IDistributedCache cache)
        {
            _repository = repository;
            _cache = cache;
        }

        public async Task<IEnumerable<Todo_Users>> GetAllAsync()
        {
            var cacheKey = GetAllUsersCacheKey;
            List<Todo_Users> user;
            var cachedData = await _cache.GetStringAsync(cacheKey);
            if (!string.IsNullOrEmpty(cachedData))
            {
                // Deserialize JSON string back to List<Product>.
                user = JsonSerializer.Deserialize<List<Todo_Users>>(cachedData) ?? new List<Todo_Users>();
            }
            else
            {
                user = (List<Todo_Users>)await _repository.GetAllAsync();
                if (user != null)
                {
                    // Serialize the product list to a JSON string.
                    var serializedData = JsonSerializer.Serialize(user);
                    // Define cache options (using sliding expiration).
                    var cacheOptions = new DistributedCacheEntryOptions()
                        .SetSlidingExpiration(TimeSpan.FromMinutes(5));
                    // Store the serialized data in Redis.
                    await _cache.SetStringAsync(cacheKey, serializedData, cacheOptions);
                }
            }
            return user ?? Enumerable.Empty<Todo_Users>();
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
        public async Task<IEnumerable<Todo_Users>> UseFilters(FiltersDTO filter)
        {
            var version = await GetCurrentVersionAsync();
            var cacheKey = $"news:filter:v{version}:{GenerateFilterKey(filter)}";

            var cachedData = await _cache.GetStringAsync(cacheKey);
            if (!string.IsNullOrEmpty(cachedData))
            {
                return JsonSerializer.Deserialize<List<Todo_Users>>(cachedData) ?? new List<Todo_Users>();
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

            return result ?? Enumerable.Empty<Todo_Users>();
        }
        private static string GenerateFilterKey(FiltersDTO filter)
        {
            var keyParts = new List<string>();

            if (filter.RegisteredObjects.HasValue)
                keyParts.Add($"regobj:{filter.RegisteredObjects}");

            if (filter.BirthDate.HasValue)
                keyParts.Add($"birthdate:{filter.BirthDate.Value:yyyyMMdd}");

            // если есть точная дата, остальные даты не учитываем
            if (filter.DateIsCreatedAt.HasValue)
            {
                keyParts.Add($"dateis:{filter.DateIsCreatedAt.Value:yyyyMMdd}");
            }
            else
            {
                // Только если DateIs == null, проверяем DateFrom и DateTo
                if (filter.DateFromCreatedAt.HasValue)
                    keyParts.Add($"from:{filter.DateFromCreatedAt.Value:yyyyMMdd}");

                if (filter.DateToCreatedAt.HasValue)
                    keyParts.Add($"to:{filter.DateToCreatedAt.Value:yyyyMMdd}");
            }

            // Если нет ни одного фильтра — ключ для "всех"
            if (keyParts.Count == 0)
                return "news:filter:all";

            return $"news:filter:{string.Join("|", keyParts)}";
        }

        public async Task<Todo_Users?> GetByIdAsync(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) { return null; }
            var cacheKey = $"Users_{id}";
            Todo_Users? user;

            var cachedData = await _cache.GetStringAsync(cacheKey);
            if (!string.IsNullOrEmpty(cachedData))
            {
                user = JsonSerializer.Deserialize<Todo_Users>(cachedData);
            }
            else
            {
                user = await _repository.GetByIdAsync(id);
                if (user != null)
                {
                    var serializedData = JsonSerializer.Serialize(user);
                    await _cache.SetStringAsync(cacheKey, serializedData, new DistributedCacheEntryOptions
                    {
                        SlidingExpiration = TimeSpan.FromMinutes(5)
                    });
                }
            }
            return user;
        }

        public async Task<Todo_Users?> AddAsync(Todo_Users User)
        {
            CheckUsers(User);

            var allist = await _repository.GetAllAsync();
            foreach (var item in allist)
            {
                if (item.Username == User.Username ||
                    item.Password == User.Password )
                {
                    throw new ArgumentException("Нельзя повторы!");
                }
            }

            var added = await _repository.AddAsync(User);

            await _cache.RemoveAsync(GetAllUsersCacheKey);
            await IncrementVersionAsync();

            return added;
        }


        public async Task<Todo_Users?> UpdateAsync(string id, Todo_Users User)
        {
            CheckUsers(User);

            var allist = await _repository.GetAllAsync();
            foreach (var item in allist)
            {
                if ((item.Username == User.Username && item.Id !=id) ||
                    item.Password == User.Password)
                {
                    throw new ArgumentException("Нельзя повторы!");
                }
            }

            var updated = await _repository.UpdateAsync(id, User);

            // 3. Инвалидируем ВЕСЬ кэш (потому что изменились данные)
            var cacheKey = $"Users_{id}";
            var serializedData = JsonSerializer.Serialize(User);
            await _cache.SetStringAsync(cacheKey, serializedData, new DistributedCacheEntryOptions
            {
                SlidingExpiration = TimeSpan.FromMinutes(5)
            });
            await _cache.RemoveAsync(GetAllUsersCacheKey);
            await IncrementVersionAsync();

            return updated;
        }


        public async Task<bool> DeleteAsync(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) { throw new ArgumentException($"ID должен быть положительным числом. Получено: {id}"); }
            var delete = await _repository.DeleteAsync(id);
            if (delete)
            {
                var cacheKey = $"Users_{id}";
                await _cache.RemoveAsync(cacheKey);
                await _cache.RemoveAsync(GetAllUsersCacheKey);
                await IncrementVersionAsync();
                return true;
            }
            throw new KeyNotFoundException($"Запись с ID {id} не найдена");
        }

        public async Task InvalidateUserCacheAsync(string newsId)
        {
            await _cache.RemoveAsync($"Users_{newsId}");
            await _cache.RemoveAsync(GetAllUsersCacheKey);
            await IncrementVersionAsync();
        }


        private static void CheckUsers(Todo_Users User)
        {
            // Проверка на null самого объекта
            if (User == null) throw new ArgumentNullException(nameof(User), "Объект пользователя не может быть null");

            // Проверка Title
            if (string.IsNullOrWhiteSpace(User.Username)) throw new ArgumentException("Никнейм не может быть пустым или состоять из пробелов");

            // Проверка Discription
            if (string.IsNullOrWhiteSpace(User.Password)) throw new ArgumentException("Пароль не может быть пустым или состоять из пробелов");

            // ПРОВЕРКА ДАТЫ НА НАЛИЧИЕ ВСЕХ КОМПОНЕНТОВ
            if (User.BirthDate == default || User.BirthDate == DateTime.MinValue) throw new ArgumentException("Дата рождения должна быть указана");

            string requiredFormat = "yyyy-MM-dd HH:mm:ss";
            // Создаем "чистую" дату без миллисекунд
            DateTime cleanDate = new DateTime(
                User.BirthDate.Year,
                User.BirthDate.Month,
                User.BirthDate.Day,
                User.BirthDate.Hour,
                User.BirthDate.Minute,
                User.BirthDate.Second
            );

            // проверка, что исходная дата не содержит лишних компонентов
            if (User.BirthDate != cleanDate) throw new ArgumentException("Дата содержит лишние компоненты");

            // проверка, что строковое представление соответствует формату
            string dateString = cleanDate.ToString(requiredFormat);
            if (!DateTime.TryParseExact(dateString, requiredFormat,
                CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            {
                throw new ArgumentException($"Дата должна быть в формате {requiredFormat}");
            }

            User.BirthDate = cleanDate;

            // ПРОВЕРКА ДАТЫ НА НАЛИЧИЕ ВСЕХ КОМПОНЕНТОВ
            if (User.CreatedAt == default || User.CreatedAt == DateTime.MinValue) throw new ArgumentException("Дата должна быть указана");


            // Создаем "чистую" дату без миллисекунд
            DateTime cleanDate2 = new DateTime(
                User.CreatedAt.Year,
                User.CreatedAt.Month,
                User.CreatedAt.Day,
                User.CreatedAt.Hour,
                User.CreatedAt.Minute,
                User.CreatedAt.Second
            );

            // проверка, что исходная дата не содержит лишних компонентов
            if (User.CreatedAt != cleanDate2) throw new ArgumentException("Дата содержит лишние компоненты");

            // проверка, что строковое представление соответствует формату
            string dateString2 = cleanDate2.ToString(requiredFormat);
            if (!DateTime.TryParseExact(dateString2, requiredFormat,
                CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            {
                throw new ArgumentException($"Дата должна быть в формате {requiredFormat}");
            }

            User.CreatedAt = cleanDate2;
            
        }
    }
}