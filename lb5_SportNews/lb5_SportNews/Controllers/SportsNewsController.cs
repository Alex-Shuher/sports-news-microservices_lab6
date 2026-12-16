using lb5_SportNews.Models;
using lb5_SportNews.Service;
using MessageBroker.Kafka.Lib;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver;
using Prometheus;
using System.Collections.Immutable;
using System.Net.Http;

namespace lb5_SportNews.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class SportsNewsController : ControllerBase
    {
        private readonly ITodoService _service;
        private readonly IMessageBus _messageBus;
        private readonly IHttpClientFactory _httpClientFactory;
        private const string ServiceName = "serviceSN";
        private const string DatabaseUnavailableMessage = "База данных недоступна";
        private const string HttpStatusUnsuccessful = "unsuccessfully";

        public SportsNewsController(ITodoService service, IMessageBus messageBus, IHttpClientFactory httpClientFactory)
        {
            _service = service;
            _messageBus = messageBus;
            _httpClientFactory = httpClientFactory;
        }

        // 1. ПОЛУЧЕНИЕ ВСЕХ ОБЪЕКТОВ
        [HttpGet]
        [AllowAnonymous]
        public async Task<IActionResult> GetAll()
        {
            try
            {
                var news = await _service.GetAllAsync();
                return Ok(news);  // 200
            }
            catch (MongoConnectionException)
            {
                MetricsRegistry.ErrorCounter.WithLabels("503", ServiceName).Inc();
                return StatusCode(503, DatabaseUnavailableMessage);
            }
            catch (Exception ex)
            {
                MetricsRegistry.ErrorCounter.WithLabels("500", ServiceName).Inc();
                return StatusCode(500, $"Ошибка сервера {ex}");
            }
        }

        // 2. ФИЛЬТРАЦИЯ ОБЪЕКТОВ
        [HttpGet("filter")]
        [AllowAnonymous]
        public async Task<IActionResult> GetByFilter([FromQuery] FiltersDTO filter)
        {
            try
            {
                var filters = await _service.UseFilters(filter);
                if (filters == null) return Ok(await _service.GetAllAsync());

                return Ok(filters); //200
            }
            catch (MongoConnectionException)
            {
                MetricsRegistry.ErrorCounter.WithLabels("503", ServiceName).Inc();
                return StatusCode(503, DatabaseUnavailableMessage);
            }
            catch (Exception ex)
            {
                MetricsRegistry.ErrorCounter.WithLabels("500", ServiceName).Inc();
                return StatusCode(500, $"Ошибка сервера {ex}");
            }
        }

        // 3. ПОЛУЧЕНИЕ ПО ID
        [HttpGet("{id:length(24)}")]
        [AllowAnonymous]
        public async Task<IActionResult> GetById(string id)
        {
            try
            {
                var news = await _service.GetByIdAsync(id);
                if (news == null) return NotFound();
                return Ok(news); //200
            }
            catch (MongoConnectionException)
            {
                MetricsRegistry.ErrorCounter.WithLabels("503", ServiceName).Inc();
                return StatusCode(503, DatabaseUnavailableMessage);
            }
            catch (Exception ex)
            {
                MetricsRegistry.ErrorCounter.WithLabels("500", ServiceName).Inc();
                return StatusCode(500, $"Ошибка сервера {ex}");
            }
        }

        // 4. ДОБАВЛЕНИЕ
        [HttpPost("{id?}")]
        [Authorize]
        public async Task<IActionResult> Create([FromBody] SportNewsDto dto, string? id)
        {

            var client = _httpClientFactory.CreateClient("UserService");
            var response = await client.GetAsync("/api/users");

            if (!response.IsSuccessStatusCode)
            {
                return StatusCode(503, new { error = "UserService unavailable" });
            }

            var users = await response.Content.ReadFromJsonAsync<List<UserFromUserService>>();

            if (users is null || users.Count == 0)
            {
                return StatusCode(503, new { error = "Нет доступных пользователей" });
            }

            if (string.IsNullOrWhiteSpace(id) || !users.Any(user => user.Id == id))
            {
                id = users[Random.Shared.Next(users.Count)].Id;
            }

            var errors = new List<string>();

            if (string.IsNullOrWhiteSpace(dto.Title)) errors.Add("Title required");
            if (string.IsNullOrWhiteSpace(dto.Discription)) errors.Add("Discription required");
            if (string.IsNullOrWhiteSpace(dto.SportType)) errors.Add("SportType required");
            if (dto.Date == DateTime.MinValue) errors.Add("Date required");
            if (string.IsNullOrWhiteSpace(dto.Author)) errors.Add("Author required");
            if (string.IsNullOrWhiteSpace(dto.Source)) errors.Add("Source required");

            if (errors.Count!=0)
            {
                MetricsRegistry.ErrorCounter.WithLabels("400", ServiceName).Inc();
                MetricsRegistry.HTTPCounter.WithLabels("POST", ServiceName, HttpStatusUnsuccessful).Inc();
                return BadRequest(new { errors });
            }

            try
            {
                Todo_SportNews news = new Todo_SportNews
                {
                    Title = dto.Title,
                    Discription = dto.Discription,
                    SportType = dto.SportType.ToLowerInvariant(),
                    Date = dto.Date,
                    Author = dto.Author,
                    Source = dto.Source,
                    IsActivated = 0,
                    ActivatedAt = null
                };

                var created = await _service.AddAsync(news);

                await _messageBus.RequestActivationAsync(created.Id, id);


                MetricsRegistry.HTTPCounter.WithLabels("POST", ServiceName, "successfully").Inc();
                return CreatedAtAction(nameof(GetById), new { id = created.Id }, created); //201
            }
            catch (ArgumentException ex)
            {
                MetricsRegistry.HTTPCounter.WithLabels("POST", ServiceName, HttpStatusUnsuccessful).Inc();
                MetricsRegistry.ErrorCounter.WithLabels("400", ServiceName).Inc();
                return BadRequest(ex.Message); //400
            }
            catch (MongoConnectionException)
            {
                MetricsRegistry.HTTPCounter.WithLabels("POST", ServiceName, HttpStatusUnsuccessful).Inc();
                MetricsRegistry.ErrorCounter.WithLabels("503", ServiceName).Inc();
                return StatusCode(503, DatabaseUnavailableMessage);
            }
            catch (Exception ex)
            {
                MetricsRegistry.HTTPCounter.WithLabels("POST", ServiceName, HttpStatusUnsuccessful).Inc();
                MetricsRegistry.ErrorCounter.WithLabels("500", ServiceName).Inc();
                return StatusCode(500, $"Ошибка сервера {ex}");
            }
        }

        // 5. ОБНОВЛЕНИЕ
        [HttpPut("{id:length(24)}")]
        [Authorize]
        public async Task<IActionResult> Update(string id, [FromBody] SportNewsDto updatedNews)
        {
            var errors = new List<string>();

            if (string.IsNullOrWhiteSpace(updatedNews.Title)) errors.Add("Title required");
            if (string.IsNullOrWhiteSpace(updatedNews.Discription)) errors.Add("Discription required");
            if (string.IsNullOrWhiteSpace(updatedNews.SportType)) errors.Add("SportType required");
            if (updatedNews.Date == DateTime.MinValue) errors.Add("Date required");
            if (string.IsNullOrWhiteSpace(updatedNews.Author)) errors.Add("Author required");
            if (string.IsNullOrWhiteSpace(updatedNews.Source)) errors.Add("Source required");

            if (errors.Count != 0)
            {
                MetricsRegistry.ErrorCounter.WithLabels("400", ServiceName).Inc();
                MetricsRegistry.HTTPCounter.WithLabels("POST", ServiceName, HttpStatusUnsuccessful).Inc();
                return BadRequest(new { errors });
            }
            try
            {
                var existingNews = await _service.GetByIdAsync(id);

                if (existingNews == null) return NotFound(); //404

                existingNews.Title = updatedNews.Title;
                existingNews.Discription = updatedNews.Discription;
                existingNews.SportType = updatedNews.SportType.ToLowerInvariant();
                existingNews.Date = updatedNews.Date;
                existingNews.Author = updatedNews.Author;
                existingNews.Source = updatedNews.Source;

                var result = await _service.UpdateAsync(id, existingNews);
                return Ok(result); //200
            }
            catch (MongoConnectionException)
            {
                MetricsRegistry.ErrorCounter.WithLabels("503", ServiceName).Inc();
                return StatusCode(503, DatabaseUnavailableMessage);
            }
            catch (Exception ex)
            {
                MetricsRegistry.ErrorCounter.WithLabels("500", ServiceName).Inc();
                return StatusCode(500, $"Ошибка сервера {ex}");
            }
        }


        // 6. УДАЛЕНИЕ
        [HttpDelete("{id:length(24)}")]
        [Authorize]
        public async Task<IActionResult> Delete(string id)
        {
            Console.WriteLine($"=== DELETE CALLED with id={id}, IsAuthenticated={User?.Identity?.IsAuthenticated} ===");
            try
            {
                await _service.DeleteAsync(id);
                return NoContent(); // 204
            }
            catch (ArgumentException ex)
            {
                MetricsRegistry.ErrorCounter.WithLabels("400", ServiceName).Inc();
                return BadRequest(ex.Message); // 400 - неверный ID
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(ex.Message); // 404 - не найдено
            }
            catch (MongoConnectionException)
            {
                MetricsRegistry.ErrorCounter.WithLabels("503", ServiceName).Inc();
                return StatusCode(503, DatabaseUnavailableMessage);
            }
            catch (Exception ex)
            {
                MetricsRegistry.ErrorCounter.WithLabels("500", ServiceName).Inc();
                return StatusCode(500, $"Ошибка сервера {ex}");
            }
        }
    }
}
