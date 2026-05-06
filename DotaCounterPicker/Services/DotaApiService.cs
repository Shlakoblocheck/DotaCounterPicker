using System;

using System.Collections.Generic;

using System.Linq;

using System.Net;

using System.Net.Http;

using System.Threading.Tasks;

using DotaCounterPicker.Models;

using Newtonsoft.Json;

using Newtonsoft.Json.Linq;



namespace DotaCounterPicker.Services

{

    /// <summary>

    /// Вспомогательная модель для десериализации элемента из GET /api/heroes.

    /// </summary>

    internal class HeroResponse

    {

        [JsonProperty("id")]

        public int Id { get; set; }



        [JsonProperty("name")]

        public string Name { get; set; }



        [JsonProperty("localized_name")]

        public string LocalizedName { get; set; }



        [JsonProperty("img")]

        public string Img { get; set; }



        [JsonProperty("primary_attr")]

        public string PrimaryAttr { get; set; }



        [JsonProperty("attack_type")]

        public string AttackType { get; set; }



        [JsonProperty("roles")]

        public List<string> Roles { get; set; }

    }



    /// <summary>

    /// Сервис для работы с OpenDota API.

    /// </summary>

    public class DotaApiService

    {

        private static readonly HttpClient _httpClient = new HttpClient

        {

            Timeout = TimeSpan.FromSeconds(20)

        };

        private const string BaseUrl = "https://api.opendota.com/api";

        private const string CdnBase = "https://api.opendota.com";

        private const string SteamCdn = "https://cdn.cloudflare.steamstatic.com/apps/dota2/images/dota_react/heroes/";

        private const string SteamItemsCdn = "https://cdn.cloudflare.steamstatic.com/apps/dota2/images/dota_react/items/";

        private const int MaxRetries = 3;

        private const int RetryDelayMs = 2000;



        /// <summary>

        /// Выполняет GET-запрос с механизмом повтора (до 3 попыток, задержка 2 сек).

        /// </summary>

        private async Task<string> SendWithRetryAsync(string url)

        {

            Exception lastException = null;



            for (int attempt = 1; attempt <= MaxRetries; attempt++)

            {

                try

                {

                    HttpResponseMessage response = await _httpClient.GetAsync(url);



                    if (response.IsSuccessStatusCode)

                        return await response.Content.ReadAsStringAsync();



                    lastException = new Exception(

                        $"API вернул код {(int)response.StatusCode} ({response.ReasonPhrase})");

                }

                catch (HttpRequestException ex)

                {

                    lastException = ex;

                }



                // Ждём перед следующей попыткой (кроме последней)

                if (attempt < MaxRetries)

                    await Task.Delay(RetryDelayMs);

            }



            throw new Exception(

                $"API недоступно после {MaxRetries} попыток. Последняя ошибка: {lastException?.Message}",

                lastException);

        }



        /// <summary>

        /// Формирует полный URL картинки с гарантией правильного слэша.

        /// </summary>

        private static string BuildImageUrl(string path)

        {

            if (string.IsNullOrEmpty(path))

                return null;



            return CdnBase + (path.StartsWith("/") ? path : "/" + path);

        }



        /// <summary>

        /// Формирует прямой URL иконки героя через Steam CDN.

        /// Принимает системное имя героя (напр. "npc_dota_hero_antimage"),

        /// обрезает префикс и возвращает прямой URL картинки.

        /// </summary>

        private static string BuildSteamHeroImageUrl(string heroSystemName)

        {

            if (string.IsNullOrEmpty(heroSystemName))

                return null;



            // Обрезаем префикс npc_dota_hero_

            const string prefix = "npc_dota_hero_";

            string shortName = heroSystemName.StartsWith(prefix)

                ? heroSystemName.Substring(prefix.Length)

                : heroSystemName;



            return $"{SteamCdn}{shortName}.png";

        }



        /// <summary>

        /// Формирует прямой URL иконки предмета через Steam CDN.

        /// Принимает системное имя предмета (напр. "blink" или "item_blink").

        /// </summary>

        private static string BuildSteamItemImageUrl(string itemKey)

        {

            if (string.IsNullOrEmpty(itemKey))

                return null;



            // Обрезаем префикс item_, если есть

            const string prefix = "item_";

            string shortName = itemKey.StartsWith(prefix)

                ? itemKey.Substring(prefix.Length)

                : itemKey;



            return $"{SteamItemsCdn}{shortName}.png";

        }



        /// <summary>

        /// Загружает список всех героев и возвращает словарь id → EntityDetails.

        /// </summary>

        public async Task<Dictionary<int, EntityDetails>> GetAllHeroesAsync()

        {

            string json = await SendWithRetryAsync($"{BaseUrl}/heroes");



            var heroes = JsonConvert.DeserializeObject<List<HeroResponse>>(json);



            return heroes.ToDictionary(

                h => h.Id,

                h =>

                {

                    // Используем системное имя для формирования прямого Steam CDN URL

                    string url = BuildSteamHeroImageUrl(h.Name);

                    System.Diagnostics.Debug.WriteLine($"DEBUG Hero: {h.LocalizedName} | name={h.Name} => {url}");

                    return new EntityDetails

                    {

                        Name = h.LocalizedName,

                        ImageUrl = url,

                        PrimaryAttr = h.PrimaryAttr,

                        AttackType = h.AttackType,

                        Roles = h.Roles

                    };

                });

        }



        /// <summary>

        /// Возвращает Top 5 контрпиков для указанного героя за последние 30 дней,

        /// отсортированных по убыванию WinRate противника.

        /// Использует OpenDota Explorer API для получения актуальных данных.

        /// </summary>

        /// <param name="heroId">ID героя, для которого ищем контрпики.</param>

        /// <param name="rankTier">Необязательный ранг (1-8). Если указан, фильтрует по дивизиону.</param>

        public async Task<List<HeroMatchup>> GetTopCountersAsync(int heroId, int? rankTier = null)

        {

            try

            {

                // Вычисляем границу: матчи за последние 30 дней

                long cutoffEpoch = new DateTimeOffset(DateTime.UtcNow.AddDays(-30)).ToUnixTimeSeconds();



                // Формируем условие фильтрации по рангу

                // avg_rank_tier — двузначное число: первая цифра = дивизион (1-8), вторая = звезда (0-5)

                string rankFilter = "";

                if (rankTier.HasValue && rankTier.Value > 0)

                {

                    int lo = (rankTier.Value - 1) * 10;

                    int hi = rankTier.Value * 10 + 9;

                    rankFilter = $" AND avg_rank_tier >= {lo} AND avg_rank_tier <= {hi}";

                }



                // SQL-запрос к public_matches через OpenDota Explorer.

                // Используем LATERAL unnest для корректного разворачивания массивов.

                // LIMIT 20000 на подзапрос targets — чтобы не перегружать БД.

                string sql = $@"

WITH targets AS (

  SELECT

    match_id,

    radiant_win,

    CASE

      WHEN {heroId} = ANY(radiant_team) THEN true

      ELSE false

    END AS hero_is_radiant,

    radiant_team,

    dire_team

  FROM public_matches

  WHERE start_time >= {cutoffEpoch}

    AND ({heroId} = ANY(radiant_team) OR {heroId} = ANY(dire_team))

    AND avg_rank_tier IS NOT NULL

    {rankFilter}

  LIMIT 20000

),

opponents AS (

  SELECT

    t.match_id,

    t.radiant_win,

    t.hero_is_radiant,

    opp.hero_id AS opponent_id

  FROM targets t,

  LATERAL unnest(

    CASE WHEN t.hero_is_radiant THEN t.dire_team ELSE t.radiant_team END

  ) AS opp(hero_id)

)

SELECT

  opponent_id AS hero_id,

  COUNT(*)    AS games_played,

  SUM(CASE

    WHEN hero_is_radiant AND NOT radiant_win THEN 1

    WHEN NOT hero_is_radiant AND radiant_win THEN 1

    ELSE 0

  END) AS wins

FROM opponents

WHERE opponent_id != {heroId}

GROUP BY opponent_id

HAVING COUNT(*) >= 30

ORDER BY (SUM(CASE

    WHEN hero_is_radiant AND NOT radiant_win THEN 1

    WHEN NOT hero_is_radiant AND radiant_win THEN 1

    ELSE 0

  END)::float / COUNT(*)) DESC

LIMIT 5";



                Console.WriteLine("===== SQL QUERY =====");

                Console.WriteLine(sql);

                Console.WriteLine("=====================");



                string encodedSql = WebUtility.UrlEncode(sql);

                string url = $"{BaseUrl}/explorer?sql={encodedSql}";



                Console.WriteLine("EXPLORER URL: " + url);



                string json = await SendWithRetryAsync(url);



                Console.WriteLine("EXPLORER RESPONSE (first 500 chars): " + json.Substring(0, Math.Min(json.Length, 500)));



                // Explorer возвращает JSON: { "command": "SELECT", "rows": [...], "rowCount": N, ... }

                var explorerResult = JObject.Parse(json);



                // Проверяем наличие ошибки от Explorer

                var errToken = explorerResult["err"];

                if (errToken != null && errToken.Type != JTokenType.Null)

                {

                    Console.WriteLine("EXPLORER ERROR: " + errToken.ToString());

                    return new List<HeroMatchup>();

                }



                var rows = explorerResult["rows"];



                if (rows == null || !rows.HasValues)

                {

                    Console.WriteLine("EXPLORER: rows is null or empty");

                    return new List<HeroMatchup>();

                }



                Console.WriteLine($"EXPLORER: got {rows.Count()} rows");



                var matchups = new List<HeroMatchup>();

                foreach (var row in rows)

                {

                    matchups.Add(new HeroMatchup

                    {

                        HeroId      = row["hero_id"]?.Value<int>() ?? 0,

                        GamesPlayed = row["games_played"]?.Value<int>() ?? 0,

                        Wins        = row["wins"]?.Value<int>() ?? 0

                    });

                }



                return matchups;

            }

            catch (Exception ex)

            {

                Console.WriteLine("===== GetTopCountersAsync ERROR =====");

                Console.WriteLine(ex.ToString());

                Console.WriteLine("=====================================");

                return new List<HeroMatchup>();

            }

        }



        /// <summary>

        /// Возвращает Top-5 ID предметов для Late Game по популярности (по убыванию).

        /// </summary>

        /// <param name="heroId">ID героя.</param>

        public async Task<List<string>> GetHeroItemsAsync(int heroId)

        {

            string json = await SendWithRetryAsync($"{BaseUrl}/heroes/{heroId}/itemPopularity");



            var data = JsonConvert.DeserializeObject<ItemPopularityResponse>(json);



            if (data?.LateGameItems == null || data.LateGameItems.Count == 0)

                return new List<string>();



            return data.LateGameItems

                .OrderByDescending(kv => kv.Value)

                .Take(5)

                .Select(kv => kv.Key)

                .ToList();

        }



        /// <summary>

        /// Загружает словарь всех предметов и возвращает Dictionary (id → EntityDetails).

        /// </summary>

        public async Task<Dictionary<int, EntityDetails>> GetItemNamesAsync()

        {

            string json = await SendWithRetryAsync($"{BaseUrl}/constants/items");



            var rawItems = JsonConvert.DeserializeObject<Dictionary<string, ItemData>>(json);



            var result = new Dictionary<int, EntityDetails>();



            foreach (var kvp in rawItems)

            {

                if (kvp.Value?.DName != null)

                {

                    // kvp.Key = системное имя предмета (напр. "blink", "black_king_bar")

                    string url = BuildSteamItemImageUrl(kvp.Key);

                    System.Diagnostics.Debug.WriteLine($"DEBUG Item: {kvp.Value.DName} | key={kvp.Key} => {url}");

                    result[kvp.Value.Id] = new EntityDetails

                    {

                        Name = kvp.Value.DName,

                        ImageUrl = url

                    };

                }

            }



            return result;

        }

    }

}