using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Munchkin.Foundation.Contracts;
using Newtonsoft.Json;

namespace Munchkin.Foundation.Data
{
    /// <summary>Loads the fixed Turkish UI table from its own localization root.</summary>
    public sealed class JsonLocalizationLoader : ILocalizationService
    {
        private readonly Dictionary<string, string> _strings;

        public JsonLocalizationLoader(ILocalizationFileProvider files)
        {
            if (files == null)
                throw new ArgumentNullException(nameof(files));
            var settings = new JsonSerializerSettings
            {
                MissingMemberHandling = MissingMemberHandling.Error,
                DateParseHandling = DateParseHandling.None,
                MaxDepth = 32,
                CheckAdditionalContent = true
            };
            string json = new UTF8Encoding(false, true).GetString(files.ReadAllBytes("ui_tr.json"));
            var entries = JsonConvert.DeserializeObject<Dictionary<string, string>>(json, settings);
            _strings = new Dictionary<string, string>(entries ?? throw new InvalidDataException("Empty UI table."),
                StringComparer.Ordinal);
            foreach (var entry in _strings)
                if (string.IsNullOrWhiteSpace(entry.Key) || entry.Value == null)
                    throw new InvalidDataException("Invalid UI table entry.");
        }

        public string Get(string key) => _strings.TryGetValue(key, out string value) ? value : key;
    }
}
