using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using System.Net.Http;

namespace MeetingsDashBoard
{
    public class ApiService
    {
        private static readonly HttpClient client = new HttpClient();
        private const string API_URL = "http://192.168.0.107:8000";
        public async Task<User> GetUser(string userId)
        {
            string url = $"{API_URL}/users/{userId}";
            HttpResponseMessage response = await client.GetAsync(url);
            response.EnsureSuccessStatusCode();
            string json = await response.Content.ReadAsStringAsync();
            return JsonConvert.DeserializeObject<User>(json);
        }
    }
}
