using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace TestProject1
{
    public class UnitTest1
    {
        // ============================================
        // МОДЕЛИ
        // ============================================

        public class LoginResponse
        {
            public string AccessToken { get; set; } = string.Empty;
            public string RefreshToken { get; set; } = string.Empty;
            public int ExpiresIn { get; set; }
            public string Username { get; set; } = string.Empty;
        }

        // ============================================
        // TEST FIXTURE
        // ============================================

        public class TestFixture : IAsyncLifetime
        {
            public HttpClient Client { get; private set; }
            private string _accessToken = string.Empty;

            public TestFixture()
            {
                Client = new HttpClient();
                Client.BaseAddress = new Uri("http://localhost:5000");
                Client.Timeout = TimeSpan.FromSeconds(30);
            }

            public async Task InitializeAsync()
            {
                await WaitForApiReady();
                await AuthenticateAsync();
            }

            private async Task WaitForApiReady()
            {
                for (int i = 0; i < 30; i++)
                {
                    try
                    {
                        var response = await Client.GetAsync("/swagger/v1/swagger.json");
                        if (response.IsSuccessStatusCode) return;
                    }
                    catch { }
                    await Task.Delay(1000);
                }
                throw new Exception("Gateway not available");
            }

            private async Task AuthenticateAsync()
            {
                var loginRequest = new { username = "string", password = "string" };
                var response = await Client.PostAsJsonAsync("/api/auth/login", loginRequest);

                if (response.IsSuccessStatusCode)
                {
                    var result = await response.Content.ReadFromJsonAsync<LoginResponse>();
                    _accessToken = result?.AccessToken ?? string.Empty;
                    if (!string.IsNullOrEmpty(_accessToken))
                    {
                        Client.DefaultRequestHeaders.Authorization =
                            new AuthenticationHeaderValue("Bearer", _accessToken);
                    }
                }
            }

            public void RemoveAuthHeader() => Client.DefaultRequestHeaders.Authorization = null;
            public void SetValidToken() => Client.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", _accessToken);
            public void SetInvalidToken() => Client.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", "fake_invalid_token_12345");

            public async Task DisposeAsync()
            {
                Client?.Dispose();
                await Task.CompletedTask;
            }
        }

        // ============================================
        // 5 ОСНОВНЫХ ТЕСТОВ
        // ============================================

        public class ApiAuthTests : IClassFixture<TestFixture>
        {
            private readonly HttpClient _client;
            private readonly TestFixture _fixture;

            public ApiAuthTests(TestFixture fixture)
            {
                _fixture = fixture;
                _client = fixture.Client;
            }

            /// <summary>
            /// ТЕСТ 1: Механизм аутентификации
            /// Проверяет, что при правильных учетных данных возвращается валидный токен
            /// </summary>
            [Fact]
            public async Task Test1_Authentication_WithValidCredentials_ReturnsToken()
            {
                // Arrange
                var request = new { username = "string", password = "string" };

                // Act
                var response = await _client.PostAsJsonAsync("/api/auth/login", request);
                var result = await response.Content.ReadFromJsonAsync<LoginResponse>();

                // Assert
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                Assert.NotNull(result);
                Assert.NotEmpty(result!.AccessToken);
                Assert.NotEmpty(result.RefreshToken);
                Assert.True(result.ExpiresIn > 0);
            }

            /// <summary>
            /// ТЕСТ 2: Отсутствие доступа к закрытым методам без токена
            /// Проверяет, что запрос к защищенному API без токена возвращает 401 Unauthorized
            /// </summary>
            [Fact]
            public async Task Test2_AccessToProtectedEndpoint_WithoutToken_ReturnsUnauthorized()
            {
                // Arrange - убираем заголовок авторизации
                _fixture.RemoveAuthHeader();

                // Act - пробуем получить доступ к защищенному методу Users API
                var response = await _client.GetAsync("/api/users");

                // Assert
                Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);

                // Cleanup - восстанавливаем токен для других тестов
                _fixture.SetValidToken();
            }

            /// <summary>
            /// ТЕСТ 3: Доступ к закрытым методам с валидным токеном
            /// Проверяет, что с полученным токеном можно успешно выполнять запросы к защищенному API
            /// </summary>
            [Fact]
            public async Task Test3_AccessToProtectedEndpoint_WithValidToken_ReturnsOk()
            {
                // Arrange - токен уже установлен в TestFixture после логина
                // (проверяем, что токен валидный)
                var token = _client.DefaultRequestHeaders.Authorization?.Parameter;
                Assert.NotNull(token);
                Assert.NotEmpty(token);

                // Act - выполняем запрос к защищенному методу
                var response = await _client.GetAsync("/api/users");

                // Assert
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            }

            /// <summary>
            /// ТЕСТ 4: Доступ с недействительным (фиктивным) токеном
            /// Проверяет, что запрос с фальшивым токеном возвращает 401 Unauthorized
            /// </summary>
            [Fact]
            public async Task Test4_AccessToProtectedEndpoint_WithFakeToken_ReturnsUnauthorized()
            {
                // Arrange - устанавливаем фиктивный/фальшивый токен
                _fixture.SetInvalidToken();

                // Act - пытаемся получить доступ
                var response = await _client.GetAsync("/api/users");

                // Assert
                Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);

                // Cleanup
                _fixture.SetValidToken();
            }

            /// <summary>
            /// ТЕСТ №5: Доступ с просроченным токеном
            /// Проверяет, что запрос с истекшим токеном возвращает 401 Unauthorized
            /// </summary>
            [Fact]
            public async Task Test5_AccessToProtectedEndpoint_WithExpiredToken_ReturnsUnauthorized()
            {
                // Arrange - создаем заведомо просроченный токен
                // Токен с exp=1600000000 (это уже прошлое время)
                var expiredToken = "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJleHAiOjE2MDAwMDAwMDB9.signature";

                _client.DefaultRequestHeaders.Authorization =
                    new AuthenticationHeaderValue("Bearer", expiredToken);

                // Act - пытаемся получить доступ
                var response = await _client.GetAsync("/api/users");

                // Assert
                Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);

                // Cleanup
                _fixture.SetValidToken();
            }
        }
    }
}