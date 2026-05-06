using Newtonsoft.Json;

namespace DotaCounterPicker.Models
{
    /// <summary>
    /// Модель для десериализации предмета из GET /api/constants/items.
    /// </summary>
    public class ItemData
    {
        [JsonProperty("id")]
        public int Id { get; set; }

        [JsonProperty("dname")]
        public string DName { get; set; }

        [JsonProperty("img")]
        public string Img { get; set; }

        [JsonProperty("icon")]
        public string Icon { get; set; }
    }
}
