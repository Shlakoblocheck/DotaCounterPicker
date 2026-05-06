using System.Collections.Generic;
using Newtonsoft.Json;

namespace DotaCounterPicker.Models
{
    /// <summary>
    /// Модель для десериализации ответа OpenDota API: GET /heroes/{hero_id}/item_popularity
    /// </summary>
    public class ItemPopularityResponse
    {
        /// <summary>
        /// Предметы на старте игры.
        /// </summary>
        [JsonProperty("start_game_items")]
        public Dictionary<string, int> StartGameItems { get; set; }

        /// <summary>
        /// Предметы ранней стадии игры.
        /// </summary>
        [JsonProperty("early_game_items")]
        public Dictionary<string, int> EarlyGameItems { get; set; }

        /// <summary>
        /// Предметы поздней стадии игры.
        /// </summary>
        [JsonProperty("late_game_items")]
        public Dictionary<string, int> LateGameItems { get; set; }
    }
}
