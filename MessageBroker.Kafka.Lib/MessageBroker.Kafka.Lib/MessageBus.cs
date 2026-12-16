using System;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Confluent.Kafka;

namespace MessageBroker.Kafka.Lib
{
    // ==================== МОДЕЛИ ====================
    public class ActivationRequest
    {
        public string NewsId { get; set; }
        public string UserId { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class ActivationResponse
    {
        public string NewsId { get; set; }
        public string UserId { get; set; }
        public bool IsActivated { get; set; }
        public DateTime ProcessedAt { get; set; }
        public string Message { get; set; }
    }

    // ==================== ИНТЕРФЕЙС ====================
    public interface IMessageBus : IDisposable
    {
        Task<bool> SendMessageAsync(string topic, string message);
        Task<bool> RequestActivationAsync(string newsId, string userId);
        Task<bool> RespondToActivationAsync(string newsId, string userId, bool isActivated, string message = null);
        void Subscribe<T>(string topic, Action<T> handler, CancellationToken cancellationToken) where T : class;
        Task<bool> HealthCheckAsync();
        void SubscribeAsync<T>(string topic, Func<T, Task> handler, CancellationToken cancellationToken) where T : class;
    }

    // ==================== КОНСТАНТЫ ====================
    public static class Topics
    {
        public const string ActivationRequest = "news.activation.request";
        public const string ActivationResponse = "news.activation.response";
    }

    // ==================== ОСНОВНОЙ КЛАСС ====================
    public sealed class MessageBus : IMessageBus
    {
        private readonly IProducer<string, string> _producer;
        private readonly string _bootstrapServers;
        private readonly string _serviceName;

        public MessageBus(string bootstrapServers, string serviceName)
        {
            _bootstrapServers = bootstrapServers;
            _serviceName = serviceName;

            var producerConfig = new ProducerConfig
            {
                BootstrapServers = bootstrapServers,
                MessageTimeoutMs = 5000,
                ClientId = serviceName
            };

            _producer = new ProducerBuilder<string, string>(producerConfig).Build();
        }

        // Отправка сообщения
        public async Task<bool> SendMessageAsync(string topic, string message)
        {
            try
            {
                await _producer.ProduceAsync(topic, new Message<string, string>
                {
                    Key = Guid.NewGuid().ToString(),
                    Value = message
                });
                return true;
            }
            catch (ProduceException<string, string> ex)
            {
                Console.WriteLine($"[{_serviceName}] Send error: {ex.Error.Reason}");
                return false;
            }
        }

        // Отправить запрос на активацию (для News Service)
        public async Task<bool> RequestActivationAsync(string newsId, string userId)
        {
            var request = new ActivationRequest
            {
                NewsId = newsId,
                UserId = userId,
                CreatedAt = DateTime.UtcNow
            };

            var json = JsonSerializer.Serialize(request);
            return await SendMessageAsync(Topics.ActivationRequest, json);
        }

        // Отправить ответ на активацию (для User Service)
        public async Task<bool> RespondToActivationAsync(string newsId, string userId, bool isActivated, string message = null)
        {
            var response = new ActivationResponse
            {
                NewsId = newsId,
                UserId = userId,
                IsActivated = isActivated,
                ProcessedAt = DateTime.UtcNow,
                Message = message ?? (isActivated ? "Activated" : "Rejected")
            };

            var json = JsonSerializer.Serialize(response);
            return await SendMessageAsync(Topics.ActivationResponse, json);
        }

        // Подписка на топик (слушаем сообщения)
        public void Subscribe<T>(string topic, Action<T> handler, CancellationToken cancellationToken) where T : class
        {
            var consumerConfig = new ConsumerConfig
            {
                GroupId = $"{_serviceName}-group",
                BootstrapServers = _bootstrapServers,
                AutoOffsetReset = AutoOffsetReset.Earliest,
                EnableAutoCommit = false
            };

            Task.Run(() =>
            {
                using var consumer = new ConsumerBuilder<string, string>(consumerConfig).Build();
                consumer.Subscribe(topic);
                Console.WriteLine($"[{_serviceName}] Subscribed to: {topic}");

                while (!cancellationToken.IsCancellationRequested)
                {
                    try
                    {
                        var consumeResult = consumer.Consume(TimeSpan.FromMilliseconds(1000));
                        if (consumeResult?.Message?.Value != null)
                        {
                            var obj = JsonSerializer.Deserialize<T>(consumeResult.Message.Value);
                            if (obj != null)
                            {
                                handler(obj);
                            }
                            consumer.Commit(consumeResult);
                        }
                    }
                    catch (ConsumeException ex)
                    {
                        Console.WriteLine($"[{_serviceName}] Consume error: {ex.Error.Reason}");
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"[{_serviceName}] Handler error: {ex.Message}");
                    }
                }
                consumer.Close();
            }, cancellationToken);
        }

        // MessageBus.cs - добавляем этот метод рядом с существующим Subscribe
        //public void SubscribeAsync<T>(string topic, Func<T, Task> handler, CancellationToken cancellationToken) where T : class
        //{
        //    var consumerConfig = new ConsumerConfig
        //    {
        //        GroupId = $"{_serviceName}-group",
        //        BootstrapServers = _bootstrapServers,
        //        AutoOffsetReset = AutoOffsetReset.Earliest,
        //        EnableAutoCommit = false
        //    };

        //    Task.Run(async () =>
        //    {
        //        using var consumer = new ConsumerBuilder<string, string>(consumerConfig).Build();
        //        consumer.Subscribe(topic);

        //        while (!cancellationToken.IsCancellationRequested)
        //        {
        //            try
        //            {
        //                var consumeResult = consumer.Consume(TimeSpan.FromMilliseconds(1000));
        //                if (consumeResult?.Message?.Value != null)
        //                {
        //                    var obj = JsonSerializer.Deserialize<T>(consumeResult.Message.Value);
        //                    if (obj != null)
        //                    {
        //                        await handler(obj);
        //                    }
        //                    consumer.Commit(consumeResult);
        //                }
        //            }
        //            catch (Exception ex)
        //            {
        //                Console.WriteLine($"[{_serviceName}] Error: {ex.Message}");
        //            }
        //        }
        //        consumer.Close();
        //    }, cancellationToken);
        //}

        public void SubscribeAsync<T>(string topic, Func<T, Task> handler, CancellationToken cancellationToken) where T : class
        {
            var consumerConfig = new ConsumerConfig
            {
                GroupId = $"{_serviceName}-group",
                BootstrapServers = _bootstrapServers,
                AutoOffsetReset = AutoOffsetReset.Earliest,
                EnableAutoCommit = false
            };

            Task.Run(async () =>
            {
                using var consumer = new ConsumerBuilder<string, string>(consumerConfig).Build();
                consumer.Subscribe(topic);
                Console.WriteLine($"[{_serviceName}] Subscribed to: {topic}");

                while (!cancellationToken.IsCancellationRequested)
                {
                    try
                    {
                        var consumeResult = consumer.Consume(TimeSpan.FromMilliseconds(1000));
                        if (consumeResult?.Message?.Value != null)
                        {
                            try
                            {
                                var obj = JsonSerializer.Deserialize<T>(consumeResult.Message.Value);
                                if (obj != null)
                                {
                                    await handler(obj);
                                }
                                // ✅ КОММИТИМ ТОЛЬКО ПОСЛЕ УСПЕШНОЙ ОБРАБОТКИ
                                consumer.Commit(consumeResult);
                            }
                            catch (Exception ex)
                            {
                                // ❌ НЕ КОММИТИМ - сообщение обработается при рестарте
                                Console.WriteLine($"[{_serviceName}] Handler error: {ex.Message}");
                                // Опционально: отправить в Dead Letter Queue
                            }
                        }
                    }
                    catch (ConsumeException ex)
                    {
                        Console.WriteLine($"[{_serviceName}] Consume error: {ex.Error.Reason}");
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"[{_serviceName}] Unexpected error: {ex.Message}");
                    }
                }
                consumer.Close();
            }, cancellationToken);
        }


        // Проверка соединения с Kafka
        public async Task<bool> HealthCheckAsync()
        {
            try
            {
                await _producer.ProduceAsync("health-check", new Message<string, string>
                {
                    Key = "ping",
                    Value = DateTime.UtcNow.ToString()
                });
                return true;
            }
            catch
            {
                return false;
            }
        }

        public void Dispose()
        {
            _producer?.Dispose();
        }
    }
}