using lb5_SportNews.Models;
using Microsoft.Extensions.Options;
using MongoDB.Driver;
using MongoDB.Driver.Linq;

namespace lb5_SportNews.Repository
{
    public class TodoRepository : ITodoRepository
    {
        private readonly IMongoCollection<Todo_SportNews> _sportNewsCollection;

        public TodoRepository(IOptions<SportNewsDatabase> SportNewsDatabase)
        {
            var mongoClient = new MongoClient(
                SportNewsDatabase.Value.ConnectionString);

            var mongoDatabase = mongoClient.GetDatabase(
                SportNewsDatabase.Value.DatabaseName);

            _sportNewsCollection = mongoDatabase.GetCollection<Todo_SportNews>(
                SportNewsDatabase.Value.SportNewsCollectionName);
        }

        public async Task<IEnumerable<Todo_SportNews>> GetAllAsync()
        {
            var count = await _sportNewsCollection.CountDocumentsAsync(_ => true);
            if (count < 1000) { return await _sportNewsCollection.Find(_ => true).ToListAsync(); }
            return await _sportNewsCollection.Aggregate().Sample(1000).ToListAsync();
        }

        public async Task<IEnumerable<Todo_SportNews>> GetFilteredAsync(FiltersDTO filter)
        {
            var result_filters = _sportNewsCollection.AsQueryable();

            if (!string.IsNullOrEmpty(filter.SportType)) { result_filters = result_filters.Where(x => string.Equals(x.SportType, filter.SportType, StringComparison.OrdinalIgnoreCase)); }
            if (!string.IsNullOrEmpty(filter.Author)) { result_filters = result_filters.Where(x => string.Equals(x.Author, filter.Author, StringComparison.OrdinalIgnoreCase)); }
            if (!string.IsNullOrEmpty(filter.Source)) { result_filters = result_filters.Where(x => string.Equals(x.Source, filter.Source, StringComparison.OrdinalIgnoreCase)); }
            if (filter.DateIs.HasValue)
            {
                var startOfDay = filter.DateIs.Value.Date;
                var endOfDay = startOfDay.AddDays(1);
                // от начала дня до начала следующего дня
                result_filters = result_filters.Where(x =>
                    x.Date >= startOfDay && x.Date < endOfDay
                );
                return await result_filters.ToListAsync();
            }
            if (filter.DateFrom.HasValue) { result_filters = result_filters.Where(x => x.Date.Date >= filter.DateFrom.Value.Date); }
            if (filter.DateTo.HasValue) { result_filters = result_filters.Where(x => x.Date.Date <= filter.DateTo.Value.Date); }
            return await result_filters.ToListAsync();
        }

        public async Task<Todo_SportNews?> GetByIdAsync(string id)
        {
            return await _sportNewsCollection.Find(sn => sn.Id == id).FirstOrDefaultAsync();
        }

        public async Task<Todo_SportNews> AddAsync(Todo_SportNews SportNew)
        {
            await _sportNewsCollection.InsertOneAsync(SportNew);
            return SportNew;
        }

        public async Task<Todo_SportNews?> UpdateAsync(string id, Todo_SportNews SportNew)
        {
            var nowSportNew = await _sportNewsCollection
                .Find(x => x.Id == id)
                .FirstOrDefaultAsync();
            if (nowSportNew == null) { return null; }

            nowSportNew.Title = SportNew.Title;
            nowSportNew.Discription = SportNew.Discription;
            nowSportNew.SportType = SportNew.SportType;
            nowSportNew.Date = SportNew.Date;
            nowSportNew.Author = SportNew.Author;
            nowSportNew.Source = SportNew.Source;

            await _sportNewsCollection.ReplaceOneAsync(
                x => x.Id == id,
                nowSportNew
            );

            return nowSportNew;
        }

        public async Task<bool> DeleteAsync(string id)
        {
            var result = await _sportNewsCollection.DeleteOneAsync(x => x.Id == id);
            return result.DeletedCount > 0;
        }
    }
}
