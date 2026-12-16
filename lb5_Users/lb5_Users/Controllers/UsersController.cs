using lb5_Users.Models;
using lb5_Users.Service;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver;

namespace lb5_Users.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class UsersController : ControllerBase
    {
        private readonly ITodoService _service;
        private const string ServiceName = "serviceU";
        private const string DatabaseUnavailableMessage = "База данных недоступна";
        private const string HttpStatusUnsuccessful = "unsuccessfully";

        public UsersController(ITodoService service)
        {
            _service = service;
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
        [HttpPost]
        [AllowAnonymous]
        public async Task<IActionResult> Create([FromBody] UsersDto dto)
        {
            /// if (!ModelState.IsValid) {MetricsRegistry.ErrorCounter.WithLabels("400", "service2").Inc(); MetricsRegistry.HTTPCounter.WithLabels("POST", "service2", "unsuccessfully").Inc(); return BadRequest(ModelState); }

            var errors = new List<string>();

            if (string.IsNullOrWhiteSpace(dto.Username)) errors.Add("Username required");
            if (string.IsNullOrWhiteSpace(dto.Password)) errors.Add("Password required");
            if (dto.BirthDate == DateTime.MinValue) errors.Add("BirthDate required");
            if (dto.CreatedAt == DateTime.MinValue) errors.Add("CreatedAt date required");

            if (errors.Count!=0)
            {
                MetricsRegistry.ErrorCounter.WithLabels("400", ServiceName).Inc();
                MetricsRegistry.HTTPCounter.WithLabels("POST", ServiceName, HttpStatusUnsuccessful).Inc();
                return BadRequest(new { errors });
            }

            try
            {
                Todo_Users news = new Todo_Users
                {
                    Username = dto.Username,
                    Password = dto.Password,
                    BirthDate = dto.BirthDate,
                    CreatedAt = dto.CreatedAt,
                    RegisteredObjects = 0
                };

                var created = await _service.AddAsync(news);
                if (created == null)
                {
                    MetricsRegistry.ErrorCounter.WithLabels("500", ServiceName).Inc();
                    MetricsRegistry.HTTPCounter.WithLabels("POST", ServiceName, HttpStatusUnsuccessful).Inc();
                    return StatusCode(500, "Не удалось создать пользователя");
                }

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
        public async Task<IActionResult> Update(string id, [FromBody] UsersDto updatedNews)
        {
            var errors = new List<string>();

            if (string.IsNullOrWhiteSpace(updatedNews.Username)) errors.Add("Username required");
            if (string.IsNullOrWhiteSpace(updatedNews.Password)) errors.Add("Password required");
            if (updatedNews.BirthDate == DateTime.MinValue) errors.Add("BirthDate required");
            if (updatedNews.CreatedAt == DateTime.MinValue) errors.Add("CreatedAt date required");

            if (errors.Count !=0)
            {
                MetricsRegistry.ErrorCounter.WithLabels("400", ServiceName).Inc();
                MetricsRegistry.HTTPCounter.WithLabels("POST", ServiceName, HttpStatusUnsuccessful).Inc();
                return BadRequest(new { errors });
            }
            try
            {
                var existingNews = await _service.GetByIdAsync(id);

                if (existingNews == null) return NotFound(); //404

                existingNews.Username = updatedNews.Username;
                existingNews.Password = updatedNews.Password;
                existingNews.BirthDate = updatedNews.BirthDate;
                existingNews.CreatedAt = updatedNews.CreatedAt;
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
