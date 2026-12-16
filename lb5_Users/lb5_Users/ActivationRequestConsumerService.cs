using lb5_Users.Models;
using lb5_Users.Service;
using MessageBroker.Kafka.Lib;
using MongoDB.Driver;


namespace lb5_Users
{
    public class ActivationRequestConsumerService : BackgroundService
    {
        private readonly IMessageBus _messageBus;
        private readonly IMongoDatabase _database;
        private readonly ILogger<ActivationRequestConsumerService> _logger;
        private readonly IServiceScopeFactory _scopeFactory;

        public ActivationRequestConsumerService(
            IMessageBus messageBus,
            IMongoDatabase database,
            IServiceScopeFactory scopeFactory,
            ILogger<ActivationRequestConsumerService> logger)
        {
            _messageBus = messageBus;
            _database = database;
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        protected override Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _messageBus.SubscribeAsync<ActivationRequest>(
                Topics.ActivationRequest,
                HandleRequest,
                stoppingToken
            );
            return Task.CompletedTask;
        }

        private async Task HandleRequest(ActivationRequest request)
        {
            try
            {
                var collection = _database.GetCollection<Todo_Users>("LineUsers");
                var user = await collection.Find(x => x.Id == request.UserId).FirstOrDefaultAsync();

                if (user != null)
                {
                    // Инкремент RegisteredObjects
                    var update = Builders<Todo_Users>.Update
                        .Inc(x => x.RegisteredObjects, 1);

                    await collection.UpdateOneAsync(x => x.Id == request.UserId, update);

                    using (var scope = _scopeFactory.CreateScope())
                    {
                        var todoService = scope.ServiceProvider.GetRequiredService<ITodoService>();
                        await todoService.InvalidateUserCacheAsync(request.UserId);
                    }
                    _logger.LogInformation("User {UserId} now has {ObjectCount} objects", request.UserId, user.RegisteredObjects + 1);
                }

                // Отправляем ответ (всегда true - по заданию "всегда да")
                await _messageBus.RespondToActivationAsync(
                    request.NewsId,
                    request.UserId,
                    true,
                    user != null ? "Activated" : "User not found"
                );
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing activation request for news {NewsId}", request.NewsId);
            }
        }
    }
}
