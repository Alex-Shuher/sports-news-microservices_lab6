using MongoDB.Bson;
using MongoDB.Driver;
using System.Text.Json;

namespace lb5_Users
{
    public class MongoMetricsHostedService : BackgroundService
    {
        private readonly IMongoDatabase _database;

        public MongoMetricsHostedService(
            IMongoDatabase database)
        {
            _database = database;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await _database.RunCommandAsync<BsonDocument>(new BsonDocument("isMaster", 1), cancellationToken: stoppingToken);
                    MetricsRegistry.MongoDbConnectionGauge.Set(1);
                }
                catch (Exception)
                {
                    MetricsRegistry.MongoDbConnectionGauge.Set(0);
                    MetricsRegistry.ErrorCounter.WithLabels("503", "serviceU").Inc();
                }
                await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
            }
        }
    }
}
