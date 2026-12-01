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
            string url = $"{API_URL}/users/{userId}";
            HttpResponseMessage response = await client.GetAsync(url);
            response.EnsureSuccessStatusCode();
            string json = await response.Content.ReadAsStringAsync();
            return JsonConvert.DeserializeObject<User>(json);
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
                                errorMessage = detail.ToString();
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
                        return new LoginResponse
                        {
                            Success = false,
                            Message = errorMessage
                        };
                    }
                    return JsonConvert.DeserializeObject<LoginResponse>(result);
                }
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
    }
    public class LoginResponse 
    {
        [JsonProperty("success")]
        public bool Success { get; set; }
        
        [JsonProperty("message")]
        public string Message { get; set; }
        
        [JsonProperty("user")]
        public UserInfo User { get; set; }
    }
    public class UserInfo
    {
        [JsonProperty("id")]
        public string id    { get; set; }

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
}
