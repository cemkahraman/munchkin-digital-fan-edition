using System.Collections.Generic;
using Munchkin.Foundation.Contracts;
using UnityEngine;
using UnityEngine.UIElements;

namespace Munchkin.Presentation.Artwork
{
    public static class TableArt
    {
        private static readonly Dictionary<string, Texture2D> Cache = new Dictionary<string, Texture2D>();
        private static readonly string[] AvatarKeys =
        {
            "Avatars/Avatar_C_BreeHornshield_Avatar",
            "Avatars/Avatar_C_PandolfPocus_Avatar",
            "Avatars/Avatar_C_MorwenGreenfoot_Avatar",
            "Avatars/Avatar_C_OttoOrcington_Avatar",
            "Avatars/Avatar_R_FredFlametoe_Avatar",
            "Avatars/Avatar_U_SallySwording_Avatar",
            "Avatars/Avatar_BrunhildeBattleaxe_Avatar",
            "Avatars/Avatar_ValorieValkyrie_Avatar",
            "Avatars/Avatar_Goblin_Avatar",
            "Avatars/Avatar_GromHairyfoot_Avatar",
            "Avatars/Avatar_KashaTheChopper_Avatar",
            "Avatars/Avatar_WizbangWondermix_Avatar",
            "Avatars/Avatar_R_MrBones_Avatar",
            "Avatars/Avatar_L_PlutoniumDragon_Avatar",
            "Avatars/Avatar_L_Bullrog_Avatar",
            "Avatars/Avatar_R_LargeAngryChicken_Avatar",
            "Avatars/Avatar_U_WannabeeVampire_Avatar",
            "Avatars/Avatar_R_CarolCatsuit_Avatar",
            "Avatars/Avatar_DoctorFunkystein_Avatar",
            "Avatars/Avatar_PoofTheDragon_Avatar"
        };

        private static Texture2D _atlas;
        private static CardIllustrations _cards;
        private static Font _titleFont;
        private static Texture2D _doorParchmentTex;
        private static Texture2D _treasureParchmentTex;
        private static Texture2D _cardSheenTex;

        public static Font TitleFont => _titleFont != null ? _titleFont : (_titleFont = Resources.Load<Font>("Fonts/CaslonAntique-Bold"));

        public static Texture2D Environment => LoadTex("TavernTable");

        public static Texture2D PlaymatEnvironment => TabletopPlaymatGenerator.GetOrCreate(Environment);

        public static Texture2D SeatTexture(string name) => LoadTex("Seats/" + name);

        public static Texture2D SlotSilhouetteTexture(CardSlot slot) => slot switch
        {
            CardSlot.Head => CardIcon("Icon_Helmet"),
            CardSlot.Armor => CardIcon("Icon_Armor"),
            CardSlot.Footwear => CardIcon("Icon_Foot"),
            CardSlot.Hand1 => CardIcon("icon_Hand"),
            CardSlot.Hand2 => CardIcon("Icon_TwoHandedItem"),
            _ => CardIcon("Icon_Strength_Small")
        };

        public static Texture2D LoadTex(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            if (Cache.TryGetValue(resourcePath, out var cached) && cached != null)
                return cached;
            var loaded = Resources.Load<Texture2D>(resourcePath);
            if (loaded != null) Cache[resourcePath] = loaded;
            return loaded;
        }

        public static Texture2D CardFrame(CardDefinition def)
        {
            if (def?.DeckType == CardDeckType.Treasure)
                return _treasureParchmentTex != null ? _treasureParchmentTex :
                    (_treasureParchmentTex = CreatePhysicalCardTexture(new Color32(242, 218, 172, 255)));
            return _doorParchmentTex != null ? _doorParchmentTex :
                (_doorParchmentTex = CreatePhysicalCardTexture(new Color32(238, 226, 202, 255)));
        }

        public static Texture2D CardSheenTexture => _cardSheenTex != null ? _cardSheenTex : (_cardSheenTex = CreateCardSheenTexture());

        private static Texture2D CreateCardSheenTexture()
        {
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
            {
                name = "CardRadialSheen",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[size * size];
            float cx = (size - 1) * 0.42f;
            float cy = (size - 1) * 0.62f;
            float maxR = size * 0.68f;
            for (int y = 0; y < size; y++)
            {
                float dy = y - cy;
                for (int x = 0; x < size; x++)
                {
                    float dx = x - cx;
                    float t = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy) / maxR);
                    byte a = (byte)Mathf.RoundToInt(t * t * 44f);
                    pixels[y * size + x] = new Color32(255, 249, 226, a);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: true);
            return tex;
        }

        private static Texture2D CreatePhysicalCardTexture(Color32 innerColor)
        {
            const int w = 256;
            const int h = 384;
            const int border = 12;
            const float outerR = 16f;
            const float innerR = 10f;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var borderColor = new Color32(66, 42, 26, 255);
            var clear = new Color32(0, 0, 0, 0);
            var pixels = new Color32[w * h];

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if (!InsideRoundedRect(x + 0.5f, y + 0.5f, 0, 0, w, h, outerR))
                    {
                        pixels[y * w + x] = clear;
                    }
                    else if (!InsideRoundedRect(x + 0.5f, y + 0.5f, border, border, w - border * 2, h - border * 2, innerR))
                    {
                        pixels[y * w + x] = borderColor;
                    }
                    else
                    {
                        // Subtle warm paper grain matching physical Munchkin cards
                        int hash = (x * 374761393 + y * 668265263) ^ (x * y);
                        int jitter = ((hash & 3) - 1);
                        byte r = (byte)Mathf.Clamp(innerColor.r + jitter, 0, 255);
                        byte g = (byte)Mathf.Clamp(innerColor.g + jitter, 0, 255);
                        byte b = (byte)Mathf.Clamp(innerColor.b + jitter - 1, 0, 255);
                        pixels[y * w + x] = new Color32(r, g, b, 255);
                    }
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: true);
            return tex;
        }

        private static bool InsideRoundedRect(float px, float py, float rx, float ry, float rw, float rh, float radius)
        {
            float cx = Mathf.Clamp(px, rx + radius, rx + rw - radius);
            float cy = Mathf.Clamp(py, ry + radius, ry + rh - radius);
            float dx = px - cx;
            float dy = py - cy;
            return (dx * dx + dy * dy) <= (radius * radius);
        }

        public static Texture2D CardBackTexture(CardDeckType kind) =>
            LoadTex(kind == CardDeckType.Door ? "Cards/CardFrame_Door" : "Cards/CardFrame_Treasure");

        public static Texture2D SquareThumbFrame(CardDefinition def)
        {
            if (def == null) return LoadTex("Cards/Frame_Item");
            if (def.Category == CardCategory.Race || def.SpecialHandlerId == "half_breed")
                return LoadTex("Cards/Frame_CardThumb_Race_Square");
            if (def.Category == CardCategory.Class || def.SpecialHandlerId == "super_munchkin")
                return LoadTex("Cards/Frame_CardThumb_Class_Square");
            return LoadTex("Cards/Frame_Item");
        }

        public static Image CardBack(CardDeckType kind) => new Image
        {
            image = CardBackTexture(kind),
            scaleMode = ScaleMode.ScaleToFit,
            pickingMode = PickingMode.Ignore
        };

        public static Texture2D CardSelectionHighlight => LoadTex("Cards/CardFrame_SelectionHighlight");

        public static Texture2D AvatarTexture(int avatarIndex)
        {
            int index = ((avatarIndex % AvatarKeys.Length) + AvatarKeys.Length) % AvatarKeys.Length;
            return LoadTex(AvatarKeys[index]);
        }

        public static Image Avatar(int avatarIndex)
        {
            var texture = AvatarTexture(avatarIndex);
            if (texture == null) return Tile(avatarIndex);
            return new Image
            {
                image = texture,
                scaleMode = ScaleMode.ScaleToFit,
                pickingMode = PickingMode.Ignore
            };
        }

        public static Texture2D MenuTexture(string name) => LoadTex("Menu/" + name);

        public static Texture2D CombatTexture(string name) => LoadTex("Combat/" + name);

        public static Texture2D DiceTexture(int face) =>
            CombatTexture($"Icon_Dice_0{Mathf.Clamp(face, 1, 6)}");

        public static Texture2D DiceSpinTexture(int frame) =>
            CombatTexture((frame & 1) == 0 ? "DiceSpin_01" : "DiceSpin_02");

        public static Texture2D CardIcon(string name) => LoadTex("Cards/" + name);

        public static Image Pile(CardDeckType kind, bool discard = false)
        {
            if (!discard)
            {
                var back = CardBackTexture(kind);
                if (back != null)
                    return new Image { image = back, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            }
            string key = discard ? (kind == CardDeckType.Door ? "Icon_Discard_Door" : "Icon_Discard_Treasure") :
                (kind == CardDeckType.Door ? "Icon_CardDoor" : "Icon_CardTreasure");
            return new Image { image = LoadTex(key), scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
        }

        public static Image Card(string artAssetId, int fallbackTile)
        {
            if (_cards == null) _cards = Resources.Load<CardIllustrations>("CardIllustrations");
            var texture = _cards?.Find(artAssetId);
            if (texture == null) return Tile(fallbackTile);
            return new Image { image = texture, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
        }

        public static Image Tile(int tile)
        {
            if (_atlas == null)
                _atlas = Resources.Load<Texture2D>("TableAtlas");
            return new Image
            {
                image = _atlas,
                uv = new Rect(tile % 4 * 0.25f, (3 - tile / 4) * 0.25f, 0.25f, 0.25f),
                scaleMode = ScaleMode.ScaleToFit,
                pickingMode = PickingMode.Ignore
            };
        }
    }
}
