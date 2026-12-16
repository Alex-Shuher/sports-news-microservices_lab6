using lb5_Users.Models;

namespace lb5_Users.Service
{
    public interface ITodoService
    {
        Task<IEnumerable<Todo_Users>> GetAllAsync();
        Task<IEnumerable<Todo_Users>> UseFilters(FiltersDTO filter);
        Task<Todo_Users?> GetByIdAsync(string id);
        Task<Todo_Users?> AddAsync(Todo_Users User);
        Task<Todo_Users?> UpdateAsync(string id, Todo_Users User);
        Task<bool> DeleteAsync(string id);
        Task InvalidateUserCacheAsync(string newsId);
    }
}
