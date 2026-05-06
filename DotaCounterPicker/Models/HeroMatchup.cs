using System.ComponentModel;
using System.Runtime.CompilerServices;
using Newtonsoft.Json;

namespace DotaCounterPicker.Models
{
    /// <summary>
    /// Модель для десериализации ответа OpenDota API: GET /heroes/{hero_id}/matchups.
    /// Реализует INotifyPropertyChanged для корректного биндинга картинок в WPF.
    /// </summary>
    public class HeroMatchup : INotifyPropertyChanged
    {
        private string _heroName;
        private string _imageUrl;

        /// <summary>
        /// ID героя-противника.
        /// </summary>
        [JsonProperty("hero_id")]
        public int HeroId { get; set; }

        /// <summary>
        /// Локализованное имя героя-противника (заполняется вручную из словаря).
        /// </summary>
        [JsonIgnore]
        public string HeroName
        {
            get => _heroName;
            set { _heroName = value; OnPropertyChanged(); }
        }

        /// <summary>
        /// URL картинки героя-противника (заполняется вручную из словаря).
        /// </summary>
        [JsonIgnore]
        public string ImageUrl
        {
            get => _imageUrl;
            set { _imageUrl = value; OnPropertyChanged(); }
        }

        /// <summary>
        /// Количество сыгранных матчей против этого героя.
        /// </summary>
        [JsonProperty("games_played")]
        public int GamesPlayed { get; set; }

        /// <summary>
        /// Количество побед против этого героя.
        /// </summary>
        [JsonProperty("wins")]
        public int Wins { get; set; }

        /// <summary>
        /// Процент побед: (Wins / GamesPlayed) * 100.
        /// Возвращает 0, если матчей не было.
        /// </summary>
        [JsonIgnore]
        public double WinRate =>
            GamesPlayed > 0
                ? (double)Wins / GamesPlayed * 100.0
                : 0.0;

        public event PropertyChangedEventHandler PropertyChanged;

        protected void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
