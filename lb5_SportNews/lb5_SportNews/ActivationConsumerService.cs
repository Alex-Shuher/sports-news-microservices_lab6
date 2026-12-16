using lb5_SportNews.Models;
using lb5_SportNews.Service;
using MessageBroker.Kafka.Lib;
using MongoDB.Driver;

namespace lb5_SportNews
{
    public class ActivationConsumerService : BackgroundService
    {
        private readonly IMessageBus _messageBus;
        private readonly IMongoDatabase _database;
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<ActivationConsumerService> _logger;

        public ActivationConsumerService(
            IMessageBus messageBus,
            IMongoDatabase database,
            IServiceScopeFactory scopeFactory,
            ILogger<ActivationConsumerService> logger)
        {
            _messageBus = messageBus;
            _database = database;
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        protected override Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _messageBus.SubscribeAsync<ActivationResponse>(
                Topics.ActivationResponse,
                HandleResponse,
                stoppingToken
            );
            return Task.CompletedTask;
        }

        private async Task HandleResponse(ActivationResponse response)
        {
            try
            {
                var collection = _database.GetCollection<Todo_SportNews>("Line5News");
                var update = Builders<Todo_SportNews>.Update
                    .Set(x => x.IsActivated, 1)
                    .Set(x => x.ActivatedAt, response.ProcessedAt);

                await collection.UpdateOneAsync(
                    x => x.Id == response.NewsId,
                    update
                );

                // Создаём scope для Scoped-сервиса ITodoService
                using (var scope = _scopeFactory.CreateScope())
                {
                    var todoService = scope.ServiceProvider.GetRequiredService<ITodoService>();
                    await todoService.InvalidateCacheForNewsAsync(response.NewsId);
                }

                _logger.LogInformation("News {NewsId} activated at {ProcessedAt}", response.NewsId, response.ProcessedAt);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing activation for news {NewsId}", response.NewsId);
            }
        }
    }
}