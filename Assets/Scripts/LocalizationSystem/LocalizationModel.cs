using System;
using System.Collections.Generic;
using System.IO;
using UI;
using UniRx;
using UnityEngine;

namespace Localization
{
    public class LocalizationModel
    {
        private const string TRANSLATIONS_PATH = "Localization";
        private const string RESOURCES_PATH = "Assets/Resources/Localization";
        private Dictionary<ELocalizationRegion, Dictionary<string, string>> _translationsCache;

        public ReactiveProperty<ELanguage> CurrentLanguage { get; } = new ReactiveProperty<ELanguage>(ELanguage.English);
        public IReadOnlyDictionary<ELocalizationRegion, Dictionary<string, string>> Translations { get; private set; }
        public LocalizationSettingsUIModel UiModel { get; } = new LocalizationSettingsUIModel();

        /// <summary>
        /// Пытается получить словарь переводов для конкретного региона локализации
        /// (например, MainMenu, ContainerUI, ItemType и т.д.).
        /// </summary>
        /// <param name="region">Регион локализации, для которого нужен словарь.</param>
        /// <param name="dict">
        /// Выходной параметр. При успехе содержит словарь вида: ключ перевода -> локализованный текст.
        /// При неуспехе будет <c>null</c>.
        /// </param>
        /// <returns>
        /// <c>true</c>, если словарь найден в уже загруженных переводах;
        /// <c>false</c>, если переводы еще не загружены или регион отсутствует.
        /// </returns>
        public bool TryGetLocalizationDictionary(ELocalizationRegion region, out Dictionary<string, string> dict)
        {
            if (Translations != null && Translations.TryGetValue(region, out dict))
                return true;

            dict = null;
            return false;
        }

        /// <summary>
        /// Загружает все файлы локализации для переданного языка и формирует общий кэш переводов.
        /// Метод проходит по всем значениям <see cref="ELocalizationRegion"/> и для каждого региона
        /// пытается прочитать соответствующий JSON-файл через <see cref="LoadRegionTranslations"/>.
        /// </summary>
        /// <param name="language">Язык, для которого нужно построить набор переводов.</param>
        /// <remarks>
        /// Если какой-то регион не удалось загрузить (например, файл поврежден), он будет пропущен,
        /// а остальные регионы продолжат загружаться.
        /// </remarks>
        internal void LoadTranslations(ELanguage language)
        {
            _translationsCache = new Dictionary<ELocalizationRegion, Dictionary<string, string>>();

            foreach (ELocalizationRegion region in Enum.GetValues(typeof(ELocalizationRegion)))
            {
                string regionFileName = $"{region}.json";
                Dictionary<string, string> regionTranslations = LoadRegionTranslations(regionFileName, language);

                if (regionTranslations != null)
                {
                    _translationsCache[region] = regionTranslations;
                }
            }

            Translations = _translationsCache;
        }

        /// <summary>
        /// Пытается получить конкретный перевод по региону и ключу.
        /// </summary>
        /// <param name="localizationRegion">Регион локализации (контекст), где искать перевод.</param>
        /// <param name="itemConfigKey">Ключ перевода внутри выбранного региона.</param>
        /// <param name="translation">
        /// Выходной параметр. При успехе содержит найденный перевод; иначе <c>null</c>.
        /// </param>
        /// <returns>
        /// <c>true</c>, если перевод найден; <c>false</c> в противном случае.
        /// </returns>
        /// <remarks>
        /// При отсутствии ключа в существующем словаре метод пишет диагностический лог,
        /// чтобы упростить поиск пропущенных локализаций.
        /// </remarks>
        internal bool TryGetTranslation(ELocalizationRegion localizationRegion, string itemConfigKey, out string translation)
        {
            if (Translations.TryGetValue(localizationRegion, out Dictionary<string, string> dict))
            {
                if (!dict.TryGetValue(itemConfigKey, out _))
                    Debug.Log($"No Translation for region: {localizationRegion}, item: {itemConfigKey}");

                if (dict.TryGetValue(itemConfigKey, out translation))
                    return true;
            }
            translation = null;
            return false;
        }

        // PRIVATE

        /// <summary>
        /// Загружает один JSON-файл локализации для указанного региона и возвращает
        /// словарь переводов в формате: ключ -> текст на выбранном языке.
        /// </summary>
        /// <param name="fileName">Имя файла региона (например, <c>MainMenu.json</c>).</param>
        /// <param name="language">Язык, который нужно извлечь из JSON-структуры.</param>
        /// <returns>
        /// Словарь переводов региона или <c>null</c>, если загрузка/парсинг завершились ошибкой.
        /// </returns>
        /// <remarks>
        /// Логика метода:
        /// 1) Пытается загрузить файл из Resources.
        /// 2) Если файла нет, создает минимальный файл-заглушку на диске.
        /// 3) В редакторе Unity обновляет AssetDatabase, затем повторно читает файл.
        /// 4) Парсит JSON и собирает словарь только для выбранного языка.
        /// </remarks>
        private Dictionary<string, string> LoadRegionTranslations(string fileName, ELanguage language)
        {
            string filePath = Path.Combine(TRANSLATIONS_PATH, Path.GetFileNameWithoutExtension(fileName));
            string fullFilePath = Path.Combine(RESOURCES_PATH, fileName);

            try
            {
                TextAsset jsonFile = Resources.Load<TextAsset>(filePath);

                if (jsonFile == null)
                {
                    Debug.LogWarning($"Localization file not found, creating default: {filePath}");

                    var defaultData = new LocalizationFileData
                    {
                        Items = new List<LocalizationItem>
                        {
                            new LocalizationItem { Key = "ui_menu_title", English = "Main Menu", Russian = "Главное меню" },
                            new LocalizationItem { Key = "ui_menu_play", English = "Play", Russian = "Играть" },
                            new LocalizationItem { Key = "ui_menu_exit", English = "Exit", Russian = "Выход" }
                        }
                    };

                    if (!Directory.Exists(RESOURCES_PATH))
                    {
                        Directory.CreateDirectory(RESOURCES_PATH);
                    }

                    string json = JsonUtility.ToJson(defaultData, prettyPrint: true);
                    File.WriteAllText(fullFilePath, json);

#if UNITY_EDITOR
                    UnityEditor.AssetDatabase.Refresh();
#endif

                    jsonFile = Resources.Load<TextAsset>(filePath);
                    if (jsonFile == null)
                    {
                        Debug.LogError($"Failed to load created localization file: {filePath}");
                        return null;
                    }
                }

                var jsonData = JsonUtility.FromJson<LocalizationFileData>(jsonFile.text);
                var result = new Dictionary<string, string>();

                foreach (var item in jsonData.Items)
                {
                    string localizedText = language switch
                    {
                        ELanguage.English => item.English,
                        ELanguage.Russian => item.Russian,
                        _ => item.English
                    };

                    result[item.Key] = localizedText;
                }

                return result;
            }
            catch (Exception e)
            {
                Debug.LogError($"Failed to load localization file {filePath}: {e.Message}");
                return null;
            }
        }

        [Serializable]
        private class LocalizationFileData
        {
            public List<LocalizationItem> Items;
        }

        [Serializable]
        private class LocalizationItem
        {
            public string Key;
            public string English;
            public string Russian;
        }
    }


}

