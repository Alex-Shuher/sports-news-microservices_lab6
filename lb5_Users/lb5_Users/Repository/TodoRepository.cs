using lb5_Users.Models;
using Microsoft.Extensions.Options;
using MongoDB.Driver;
using MongoDB.Driver.Linq;

namespace lb5_Users.Repository
{
    public class TodoRepository : ITodoRepository
    {
        private readonly IMongoCollection<Todo_Users> _usersCollection;

        public TodoRepository(IOptions<UsersDatabase> UsersDatabase)
        {
            var mongoClient = new MongoClient(
                UsersDatabase.Value.ConnectionString);

            var mongoDatabase = mongoClient.GetDatabase(
                UsersDatabase.Value.DatabaseName);

            _usersCollection = mongoDatabase.GetCollection<Todo_Users>(
                UsersDatabase.Value.UsersCollectionName);
        }

        public async Task<IEnumerable<Todo_Users>> GetAllAsync()
        {
            var count = await _usersCollection.CountDocumentsAsync(_ => true);
            if (count < 1000) { return await _usersCollection.Find(_ => true).ToListAsync(); }
            return await _usersCollection.Aggregate().Sample(1000).ToListAsync();
        }

        public async Task<IEnumerable<Todo_Users>> GetFilteredAsync(FiltersDTO filter)
        {
            var result_filters = _usersCollection.AsQueryable();

            if (filter.RegisteredObjects.HasValue) { result_filters = result_filters.Where(x => x.RegisteredObjects == filter.RegisteredObjects); }
            if (filter.BirthDate.HasValue) { result_filters = result_filters.Where(x => x.BirthDate == filter.BirthDate); }
            if (filter.DateIsCreatedAt.HasValue)
            {
                var startOfDay = filter.DateIsCreatedAt.Value.Date;
                var endOfDay = startOfDay.AddDays(1);
                // от начала дня до начала следующего дня
                result_filters = result_filters.Where(x =>
                    x.CreatedAt >= startOfDay && x.CreatedAt < endOfDay
                );
                return await result_filters.ToListAsync();
            }
            if (filter.DateFromCreatedAt.HasValue) { result_filters = result_filters.Where(x => x.CreatedAt.Date >= filter.DateFromCreatedAt.Value.Date); }
            if (filter.DateToCreatedAt.HasValue) { result_filters = result_filters.Where(x => x.CreatedAt.Date <= filter.DateToCreatedAt.Value.Date); }
            return await result_filters.ToListAsync();
        }

        public async Task<Todo_Users?> GetByIdAsync(string id)
        {
            return await _usersCollection.Find(sn => sn.Id == id).FirstOrDefaultAsync();
        }

        public async Task<Todo_Users> AddAsync(Todo_Users User)
        {
            await _usersCollection.InsertOneAsync(User);
            return User;
        }

        public async Task<Todo_Users?> UpdateAsync(string id, Todo_Users User)
        {
            var nowUser = await _usersCollection
                .Find(x => x.Id == id)
                .FirstOrDefaultAsync();
            if (nowUser == null) { return null; }

            nowUser.Username = User.Username;
            nowUser.Password = User.Password;
            nowUser.BirthDate = User.BirthDate;
            nowUser.CreatedAt = User.CreatedAt;

            await _usersCollection.ReplaceOneAsync(
                x => x.Id == id,
                nowUser
            );

            return nowUser;
        }

        public async Task<bool> DeleteAsync(string id)
        {
            var result = await _usersCollection.DeleteOneAsync(x => x.Id == id);
            return result.DeletedCount > 0;
        }
    }
}
