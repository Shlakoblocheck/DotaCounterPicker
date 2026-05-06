using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using DotaCounterPicker.Models;
using DotaCounterPicker.Services;

namespace DotaCounterPicker
{
    /// <summary>
    /// Вспомогательный класс для отображения героя в ListBox.
    /// </summary>
    public class HeroItem : INotifyPropertyChanged
    {
        private int _id;
        private string _name;
        private string _imageUrl;
        private string _primaryAttr;
        private string _attackType;
        private List<string> _roles;

        public int Id
        {
            get => _id;
            set { _id = value; OnPropertyChanged(); }
        }

        public string Name
        {
            get => _name;
            set { _name = value; OnPropertyChanged(); }
        }

        public string ImageUrl
        {
            get => _imageUrl;
            set { _imageUrl = value; OnPropertyChanged(); }
        }

        public string PrimaryAttr
        {
            get => _primaryAttr;
            set { _primaryAttr = value; OnPropertyChanged(); }
        }

        public string AttackType
        {
            get => _attackType;
            set { _attackType = value; OnPropertyChanged(); }
        }

        public List<string> Roles
        {
            get => _roles;
            set { _roles = value; OnPropertyChanged(); OnPropertyChanged(nameof(RolesString)); }
        }

        /// <summary>
        /// Роли через запятую для отображения в UI.
        /// </summary>
        public string RolesString => _roles != null && _roles.Count > 0
            ? string.Join(", ", _roles)
            : "—";

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    /// <summary>
    /// Вспомогательный класс для отображения предмета в ListBox.
    /// </summary>
    public class ItemDisplay : INotifyPropertyChanged
    {
        private string _name;
        private string _imageUrl;

        public string Name
        {
            get => _name;
            set { _name = value; OnPropertyChanged(); }
        }

        public string ImageUrl
        {
            get => _imageUrl;
            set { _imageUrl = value; OnPropertyChanged(); }
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    /// <summary>
    /// Вспомогательный класс для элементов ComboBox рангов.
    /// </summary>
    public class RankOption
    {
        public string DisplayName { get; set; }
        public int? RankTier { get; set; }

        public override string ToString() => DisplayName;
    }

    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        private readonly DotaApiService _apiService = new DotaApiService();

        /// <summary>
        /// Флаг: данные загружены, можно реагировать на события UI.
        /// </summary>
        private bool _isDataLoaded = false;

        /// <summary>
        /// Словарь id → EntityDetails для всех героев.
        /// </summary>
        private Dictionary<int, EntityDetails> _heroData;

        /// <summary>
        /// Словарь id → EntityDetails для всех предметов.
        /// </summary>
        private Dictionary<int, EntityDetails> _itemData;

        public MainWindow()
        {
            InitializeComponent();

            // Заполняем ComboBox рангов
            // OpenDota rank tiers: 1=Herald, 2=Guardian, 3=Crusader, 4=Archon,
            // 5=Legend, 6=Ancient, 7=Divine, 8=Immortal
            RankComboBox.ItemsSource = new List<RankOption>
            {
                new RankOption { DisplayName = "All Ranks",        RankTier = null },
                new RankOption { DisplayName = "Herald/Guardian",   RankTier = 2 },
                new RankOption { DisplayName = "Crusader/Archon",   RankTier = 4 },
                new RankOption { DisplayName = "Legend/Ancient",    RankTier = 6 },
                new RankOption { DisplayName = "Divine/Immortal",   RankTier = 8 },
            };
            RankComboBox.SelectedIndex = 0;

            Loaded += MainWindow_Loaded;
        }

        /// <summary>
        /// При загрузке окна — получаем полный список героев и предметов из API.
        /// </summary>
        private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            LoadingOverlay.Visibility = Visibility.Visible;
            try
            {
                _heroData = await _apiService.GetAllHeroesAsync();
                _itemData = await _apiService.GetItemNamesAsync();

                var heroItems = _heroData
                    .OrderBy(h => h.Value.Name)
                    .Select(h => new HeroItem
                    {
                        Id = h.Key,
                        Name = h.Value.Name,
                        ImageUrl = h.Value.ImageUrl,
                        PrimaryAttr = h.Value.PrimaryAttr,
                        AttackType = h.Value.AttackType,
                        Roles = h.Value.Roles
                    })
                    .ToList();

                HeroesList.ItemsSource = heroItems;

                // Разрешаем обработку событий UI
                _isDataLoaded = true;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка загрузки данных: {ex.Message}", "Ошибка API");
            }
            finally
            {
                LoadingOverlay.Visibility = Visibility.Collapsed;
            }
        }

        // ───────────── Обработчики событий ─────────────

        /// <summary>
        /// Обработчик выбора героя — вызывает UpdateCounters().
        /// </summary>
        private async void HeroesList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            await UpdateCounters();
        }

        /// <summary>
        /// Обработчик смены ранга — вызывает UpdateCounters().
        /// </summary>
        private async void RankComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            await UpdateCounters();
        }

        // ───────────── Основная логика загрузки ─────────────

        /// <summary>
        /// Центральный метод: загружает контрпики и предметы
        /// для текущего выбранного героя с учётом текущего ранга.
        /// Вызывается при смене героя И при смене ранга.
        /// </summary>
        private async Task UpdateCounters()
        {
            System.Diagnostics.Debug.WriteLine("--- UPDATE START ---");

            // Защита: не делаем ничего, пока данные не загружены или герой не выбран
            if (!_isDataLoaded)
            {
                System.Diagnostics.Debug.WriteLine("--- UPDATE SKIP: data not loaded ---");
                return;
            }

            if (!(HeroesList.SelectedItem is HeroItem selectedHero))
                return;

            // Берём ID героя
            int heroId = selectedHero.Id;

            // Берём выбранный ранг (null = All Ranks → без фильтра)
            int? rankTier = null;
            if (RankComboBox.SelectedItem is RankOption selectedRank)
                rankTier = selectedRank.RankTier;

            // Показываем Тинкера
            LoadingOverlay.Visibility = Visibility.Visible;
            try
            {
                // ─── 1. Контрпики ───
                var counters = await _apiService.GetTopCountersAsync(heroId, rankTier);

                // Подставляем имена и картинки из словаря
                foreach (var matchup in counters)
                {
                    if (_heroData.TryGetValue(matchup.HeroId, out var details))
                    {
                        matchup.HeroName = details.Name;
                        matchup.ImageUrl = details.ImageUrl;
                    }
                    else
                    {
                        matchup.HeroName = $"Hero #{matchup.HeroId}";
                    }
                }

                // Сбрасываем, чтобы WPF гарантированно перерисовал таблицу
                CountersList.ItemsSource = null;
                CountersList.ItemsSource = counters;

                // DEBUG: детальный лог
                string rankName = (RankComboBox.SelectedItem is RankOption r) ? r.DisplayName : "?";
                System.Diagnostics.Debug.WriteLine($"DEBUG: Hero: {selectedHero.Name}, Rank: {rankName}, Counters: {counters.Count}");
                if (counters.Count > 0)
                    System.Diagnostics.Debug.WriteLine($"DEBUG: First Counter: {counters[0].HeroName}, Winrate: {counters[0].WinRate:F1}%");

                // ─── 2. Предметы (Late Game) ───
                var topItems = await _apiService.GetHeroItemsAsync(heroId);

                var itemDisplayList = topItems
                    .Select(id =>
                    {
                        if (int.TryParse(id, out int itemId) && _itemData.TryGetValue(itemId, out var details))
                            return new ItemDisplay { Name = details.Name, ImageUrl = details.ImageUrl };
                        return new ItemDisplay { Name = $"Неизвестно ({id})" };
                    })
                    .ToList();

                ItemsList.ItemsSource = null;
                ItemsList.ItemsSource = itemDisplayList;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка загрузки данных: {ex.Message}", "Ошибка API");
            }
            finally
            {
                // Прячем Тинкера
                LoadingOverlay.Visibility = Visibility.Collapsed;
            }
        }
    }
}