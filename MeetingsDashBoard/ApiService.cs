using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Net.Http.Headers;

namespace MeetingsDashBoard
{
    public class ApiService
    {
        private static readonly HttpClient client = new HttpClient();
        //private const string API_URL = "http://192.168.0.:8000";  // старый айпи, актуальный в файл в AppData
        private string API_URL = GetIpAddress.GetIpAddressFromAppData();
        public async Task<User> GetUser(string userId)
        {
            string url = $"{API_URL}/user/{userId}";
            HttpResponseMessage response = await client.GetAsync(url);
            response.EnsureSuccessStatusCode();
            string json = await response.Content.ReadAsStringAsync();
            return JsonConvert.DeserializeObject<User>(json);
        }
        public void SetToken(string token)
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }
        // Текст ошибки из ответа сервера. Всё, что пришло не по-русски (тексты FastAPI и т. п.), заменяем русским по коду ответа
        private static string ExtractError(string result, System.Net.HttpStatusCode status)
        {
            string message = null;
            try
            {
                var detail = JObject.Parse(result)["detail"];
                if (detail != null && detail.Type == JTokenType.String)
                    message = detail.ToString();
                else if (detail != null && detail.Type == JTokenType.Array)
                    message = "Проверьте введённые данные";
            }
            catch { }

            if (message == "Not authenticated") return "Требуется повторный вход";
            if (!string.IsNullOrWhiteSpace(message) && HasCyrillic(message)) return message;

            switch ((int)status)
            {
                case 400: return "Некорректный запрос";
                case 401: return "Требуется повторный вход";
                case 403: return "Недостаточно прав";
                case 404: return "Адрес не найден на сервере. Обновите и перезапустите сервер";
                case 405: return "Сервер не поддерживает этот запрос. Обновите и перезапустите сервер";
                case 409: return "Такая запись уже существует";
                case 422: return "Проверьте введённые данные";
                case 429: return "Слишком много попыток. Повторите позже";
                default:
                    return (int)status >= 500 ? "Ошибка сервера. Попробуйте позже" : "Не удалось выполнить запрос";
            }
        }

        private static bool HasCyrillic(string s)
        {
            foreach (char c in s)
                if ((c >= '\u0410' && c <= '\u044F') || c == '\u0401' || c == '\u0451') return true;
            return false;
        }

        // Понятный пользователю текст по любому исключению (для окон и надписей с ошибкой)
        public static string ErrorText(Exception ex)
        {
            if (ex is HttpRequestException || ex is TaskCanceledException)
                return "Не удалось связаться с сервером";

            return !string.IsNullOrWhiteSpace(ex.Message) && HasCyrillic(ex.Message)
                ? ex.Message
                : "Произошла ошибка. Попробуйте ещё раз";
        }
        public async Task<List<AdminUser>> GetAdminUsersAsync()
        {
            using (HttpResponseMessage response = await client.GetAsync(API_URL + "/admin/users"))
            {
                string result = await response.Content.ReadAsStringAsync();
                if (!response.IsSuccessStatusCode)
                    throw new Exception(ExtractError(result, response.StatusCode));
                return JsonConvert.DeserializeObject<List<AdminUser>>(result);
            }
        }
        public async Task SaveTokenAsync(string token)
        {
            string json = JsonConvert.SerializeObject(new { token = token });
            using (var content = new StringContent(json, Encoding.UTF8, "application/json"))
            using (HttpResponseMessage response = await client.PostAsync(API_URL + "/admin/tokens/save", content))
            {
                if (response.IsSuccessStatusCode) return;

                string result = await response.Content.ReadAsStringAsync();
                string message = "Не удалось сохранить токен";
                try
                {
                    var detail = JObject.Parse(result)["detail"];
                    if (detail != null && detail.Type == JTokenType.String)
                        message = detail.ToString();
                }
                catch { }
                throw new Exception(message);
            }
        }

        // Категории заявок (для выпадающего списка)
        public async Task<List<CategoryItem>> GetCategoriesAsync()
        {
            using (HttpResponseMessage response = await client.GetAsync(API_URL + "/categories"))
            {
                string result = await response.Content.ReadAsStringAsync();
                if (!response.IsSuccessStatusCode)
                    throw new Exception(ExtractError(result, response.StatusCode));
                return JsonConvert.DeserializeObject<List<CategoryItem>>(result);
            }
        }

        // Создать заявку. Автора сервер определяет сам по токену входа
        public async Task CreateRequestAsync(int categoryId, string name, DateTime date, int durationMinutes, string description, bool isSecret)
        {
            string json = JsonConvert.SerializeObject(new
            {
                categoryId = categoryId,
                name = name,
                date = date.ToString("yyyy-MM-dd'T'HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture),
                duration = durationMinutes,
                description = string.IsNullOrWhiteSpace(description) ? null : description,
                isSecret = isSecret
            });

            using (var content = new StringContent(json, Encoding.UTF8, "application/json"))
            using (HttpResponseMessage response = await client.PostAsync(API_URL + "/requests", content))
            {
                if (!response.IsSuccessStatusCode)
                    throw new Exception(ExtractError(await response.Content.ReadAsStringAsync(), response.StatusCode));
            }
        }

        // Заявки текущего пользователя (по токену входа)
        public async Task<List<RequestItem>> GetMyRequestsAsync()
        {
            using (HttpResponseMessage response = await client.GetAsync(API_URL + "/requests/my"))
            {
                string result = await response.Content.ReadAsStringAsync();
                if (!response.IsSuccessStatusCode)
                    throw new Exception(ExtractError(result, response.StatusCode));
                return JsonConvert.DeserializeObject<List<RequestItem>>(result);
            }
        }

        // Заявки для календаря: свои + согласованные чужие. Чужие секретные приходят уже без названия и описания
        public async Task<List<RequestItem>> GetVisibleRequestsAsync()
        {
            using (HttpResponseMessage response = await client.GetAsync(API_URL + "/requests/visible"))
            {
                string result = await response.Content.ReadAsStringAsync();
                if (!response.IsSuccessStatusCode)
                    throw new Exception(ExtractError(result, response.StatusCode));
                return JsonConvert.DeserializeObject<List<RequestItem>>(result);
            }
        }

        // Проверка токена восстановления: есть ли он и не использован ли
        public async Task CheckTokenAsync(string token)
        {
            string json = JsonConvert.SerializeObject(new { token = token });
            using (var content = new StringContent(json, Encoding.UTF8, "application/json"))
            using (HttpResponseMessage response = await client.PostAsync(API_URL + "/check_token", content))
            {
                if (!response.IsSuccessStatusCode)
                    throw new Exception(ExtractError(await response.Content.ReadAsStringAsync(), response.StatusCode));
            }
        }

        // Смена пароля по токену. На сервер уходит готовый хеш пароля, а не сам пароль
        public async Task ChangePasswordAsync(string email, string token, string passwordHash)
        {
            string json = JsonConvert.SerializeObject(new { email = email, token = token, passwordHash = passwordHash });
            using (var content = new StringContent(json, Encoding.UTF8, "application/json"))
            using (HttpResponseMessage response = await client.PostAsync(API_URL + "/change_pwd", content))
            {
                if (!response.IsSuccessStatusCode)
                    throw new Exception(ExtractError(await response.Content.ReadAsStringAsync(), response.StatusCode));
            }
        }

        public async Task UpdateUserAsync(AdminUser u)
        {
            string json = JsonConvert.SerializeObject(new
            {
                firstName = u.FirstName,
                middleName = u.MiddleName,
                lastName = u.LastName,
                email = u.Email,
                role = u.Role,
                isActive = u.IsActive
            });

            using (var content = new StringContent(json, Encoding.UTF8, "application/json"))
            using (HttpResponseMessage response = await client.PutAsync($"{API_URL}/admin/users/{u.Id}", content))
            {
                if (!response.IsSuccessStatusCode)
                    throw new Exception(ExtractError(await response.Content.ReadAsStringAsync(), response.StatusCode));
            }
        }


        public async Task<LoginResponse> LoginAsync(string email, string password)
        {
            var loginData = new
            {
                email = email,
                password = password
            };
            string json = JsonConvert.SerializeObject(loginData);
            using (var content = new StringContent(json, Encoding.UTF8, "application/json"))
            {
                using (HttpResponseMessage response = await client.PostAsync(API_URL + "/login", content))
                { 

                    string result = await response.Content.ReadAsStringAsync();


                    if (!response.IsSuccessStatusCode)
                    {
                        string errorMessage = "Ошибка авторизации";

                        try
                        {
                            var errorJson = JObject.Parse(result);
                            var detail = errorJson["detail"];

                            if (detail != null && detail.Type == JTokenType.String)
                            {
                                errorMessage = HasCyrillic(detail.ToString()) ? detail.ToString() : "Ошибка авторизации";
                            }
                            else if (detail != null && detail.Type == JTokenType.Array)
                            {
                                errorMessage = "В поле ввода Email введены некорректные значения";
                            }
                        }
                        catch
                        {
                            //оставляем дефолт
                        }
                        // сервер просит подождать (блокировка после неверных попыток)
                        int retryAfter = 0;
                        var ra = response.Headers.RetryAfter;
                        if (ra != null && ra.Delta.HasValue)
                            retryAfter = (int)Math.Ceiling(ra.Delta.Value.TotalSeconds);

                        return new LoginResponse
                        {
                            Success = false,
                            Message = errorMessage,
                            RetryAfter = retryAfter
                        };
                    }
                    return JsonConvert.DeserializeObject<LoginResponse>(result);
                }
            }


        }

    }
    public class LoginResponse
    {
        [JsonProperty("success")]
        public bool Success { get; set; }

        [JsonProperty("message")]
        public string Message { get; set; }

        [JsonProperty("user")]
        public UserInfo User { get; set; }
        [JsonProperty("token")]
        public string Token { get; set; }

        // сколько секунд вход заблокирован (приходит в заголовке Retry-After, не из JSON)
        [JsonIgnore]
        public int RetryAfter { get; set; }
    }
    public class UserInfo
    {
        [JsonProperty("id")]
        public string id { get; set; }

        [JsonProperty("email")]
        public string email { get; set; }

        [JsonProperty("firstName")]
        public string firstName { get; set; }

        [JsonProperty("middleName")]
        public string middleName { get; set; }

        [JsonProperty("lastName")]
        public string lastName { get; set; }
        [JsonProperty("role")]
        public string role { get; set; }
    }
    public class ApiError
    {
        [JsonProperty("detail")]
        public string Detail { get; set; }
    }
    public class RequestItem
    {
        [JsonProperty("id")] public int Id { get; set; }
        [JsonProperty("name")] public string Name { get; set; }
        [JsonProperty("description")] public string Description { get; set; }
        [JsonProperty("date")] public DateTime Date { get; set; }          // начало мероприятия
        [JsonProperty("duration")] public int Duration { get; set; }           // продолжительность, минуты
        [JsonProperty("categoryId")] public int CategoryId { get; set; }
        [JsonProperty("categoryName")] public string CategoryName { get; set; }
        [JsonProperty("isApproved")] public bool IsApproved { get; set; }
        [JsonProperty("isSecret")] public bool IsSecret { get; set; }
        [JsonProperty("isMine")] public bool IsMine { get; set; }              // заявка текущего пользователя

        // Чужая секретная заявка: видно только, что время занято
        [JsonIgnore]
        public bool IsBusy { get { return !IsMine && IsSecret; } }

        // Окончание мероприятия
        [JsonIgnore]
        public DateTime End { get { return Date.AddMinutes(Duration); } }
    }

    public class CategoryItem
    {
        [JsonProperty("id")]
        public int Id { get; set; }

        [JsonProperty("name")]
        public string Name { get; set; }
    }

    public class AdminUser
    {
        [JsonProperty("id")] public string Id { get; set; }
        [JsonProperty("email")] public string Email { get; set; }
        [JsonProperty("firstName")] public string FirstName { get; set; }
        [JsonProperty("middleName")] public string MiddleName { get; set; }
        [JsonProperty("lastName")] public string LastName { get; set; }
        [JsonProperty("role")] public int Role { get; set; }
        [JsonProperty("isActive")] public bool IsActive { get; set; }
    }

}