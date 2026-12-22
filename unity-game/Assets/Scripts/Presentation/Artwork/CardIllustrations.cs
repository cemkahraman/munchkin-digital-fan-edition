using System;
using System.Collections.Generic;
using UnityEngine;

namespace Munchkin.Presentation.Artwork
{
    public sealed class CardIllustrations : ScriptableObject
    {
        [SerializeField] private Texture2D[] illustrations;
        private Dictionary<string, Texture2D> _byName;

        public Texture2D Find(string artAssetId)
        {
            if (string.IsNullOrEmpty(artAssetId)) return null;
            if (_byName == null)
            {
                _byName = new Dictionary<string, Texture2D>(StringComparer.Ordinal);
                foreach (var texture in illustrations)
                    if (texture != null) _byName.Add(texture.name, texture);
            }
            return _byName.TryGetValue(artAssetId, out var art) ? art : null;
        }
    }
}
