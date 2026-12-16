using lb5_SportNews.Models;

namespace lb5_SportNews.Service
{
    public interface ITodoService
    {
        Task<IEnumerable<Todo_SportNews>> GetAllAsync();
        Task<IEnumerable<Todo_SportNews>> UseFilters(FiltersDTO filter);
        Task<Todo_SportNews?> GetByIdAsync(string id);
        Task<Todo_SportNews?> AddAsync(Todo_SportNews SportNew);
        Task<Todo_SportNews?> UpdateAsync(string id, Todo_SportNews SportNew);
        Task<bool> DeleteAsync(string id);
        Task InvalidateCacheForNewsAsync(string newsId);
    }
}
