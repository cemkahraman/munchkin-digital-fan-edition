using System;
using System.Globalization;
using System.Linq;
using Munchkin.Foundation.Contracts;
using Munchkin.Presentation.Artwork;
using UnityEngine;
using UnityEngine.UIElements;

namespace Munchkin.Presentation.Tabletop
{
    public sealed partial class TabletopView
    {
        private const float VictoryReactionWindowMs = 20000f;
        private const float EscapeReactionWindowMs = 10000f;
        private static readonly string[] TenthSecondStrings = BuildTenthSecondStrings();

        private VisualElement _fuseWrap;
        private VisualElement _fusePipsRow;
        private VisualElement _fuseFill;
        private VisualElement _fuseSpark;
        private Label _fuseTimeLbl;
        private int _lastFuseSeatMask = -1;
        private int _lastFuseSeatCount = -1;
        private int _lastFuseFighterHash = -1;

        private static string[] BuildTenthSecondStrings()
        {
            var table = new string[201];
            for (int i = 0; i < table.Length; i++)
                table[i] = (i * 0.1f).ToString("0.0", CultureInfo.InvariantCulture) + " sn";
            return table;
        }

        private void InitJuiceAndFuse(VisualElement mount)
        {
            _fuseWrap = mount.Q("combat-fuse-wrap");
            if (_fuseWrap == null) return;
            _fuseWrap.Clear();

            var topRow = new VisualElement { pickingMode = PickingMode.Ignore };
            topRow.AddToClassList("combat-fuse-row");

            _fusePipsRow = new VisualElement { name = "combat-fuse-pips", pickingMode = PickingMode.Ignore };
            _fusePipsRow.AddToClassList("combat-fuse-pips");
            topRow.Add(_fusePipsRow);

            var track = new VisualElement { name = "combat-fuse-track", pickingMode = PickingMode.Ignore };
            track.AddToClassList("combat-fuse-track");

            _fuseFill = new VisualElement { name = "combat-fuse-fill", pickingMode = PickingMode.Ignore };
            _fuseFill.AddToClassList("combat-fuse-fill");
            track.Add(_fuseFill);

            _fuseSpark = new VisualElement { name = "combat-fuse-spark", pickingMode = PickingMode.Ignore };
            _fuseSpark.AddToClassList("combat-fuse-spark");
            var sparkTex = TableArt.CombatTexture("timerFuse");
            if (sparkTex != null)
                _fuseSpark.style.backgroundImage = new StyleBackground(sparkTex);
            track.Add(_fuseSpark);
            topRow.Add(track);

            _fuseTimeLbl = new Label("20.0 sn")
            {
                name = "combat-fuse-time",
                pickingMode = PickingMode.Ignore,
                enableRichText = false
            };
            _fuseTimeLbl.AddToClassList("combat-fuse-time");
            if (TableArt.TitleFont != null)
                _fuseTimeLbl.style.unityFontDefinition = FontDefinition.FromFont(TableArt.TitleFont);
            topRow.Add(_fuseTimeLbl);

            _fuseWrap.Add(topRow);
            _fuseWrap.style.display = DisplayStyle.None;
        }

        private void UpdateCombatFuseBar(ClientMatchState state)
        {
            if (_fuseWrap == null) return;
            CombatState combat = state?.Combat;
            long remMs = state == null ? 0L : (state.ReactionRemaining > 0 ? state.ReactionRemaining : state.EscapeRemaining);

            if (combat == null || state.Phase != TurnPhase.CombatSubflow || remMs <= 0)
            {
                _fuseWrap.style.display = DisplayStyle.None;
                _lastFuseSeatMask = -1;
                return;
            }

            float maxMs = state.ReactionRemaining > 0 ? VictoryReactionWindowMs : EscapeReactionWindowMs;
            float normalized = Mathf.Clamp01(remMs / maxMs);

            _fuseFill.style.scale = new Scale(new Vector3(normalized, 1f, 1f));
            _fuseSpark.style.left = Length.Percent(normalized * 100f);

            int tenthIdx = Mathf.Clamp(Mathf.CeilToInt(remMs / 100f), 0, TenthSecondStrings.Length - 1);
            _fuseTimeLbl.text = TenthSecondStrings[tenthIdx];

            int fighterHash = (combat.Owner.Value * 397) ^ (combat.Helper?.Value ?? 0);
            if (_lastFuseSeatMask != combat.VictoryPassedMask ||
                _lastFuseSeatCount != state.Seats.Count ||
                _lastFuseFighterHash != fighterHash)
            {
                _lastFuseSeatMask = combat.VictoryPassedMask;
                _lastFuseSeatCount = state.Seats.Count;
                _lastFuseFighterHash = fighterHash;
                _fusePipsRow.Clear();

                for (int i = 0; i < state.Seats.Count; i++)
                {
                    ClientSeatState seat = state.Seats[i];
                    if (seat.Dead || seat.Id == combat.Owner || seat.Id == combat.Helper) continue;
                    bool passed = combat.HasPassedVictory(i);
                    var pip = new Label(passed ? $"✓ {ShortName(seat.Name)}" : $"… {ShortName(seat.Name)}")
                    {
                        name = "pass-pip-" + seat.Id.Value,
                        pickingMode = PickingMode.Ignore,
                        enableRichText = false
                    };
                    pip.AddToClassList("combat-pass-pip");
                    pip.AddToClassList(passed ? "pip-passed" : "pip-waiting");
                    _fusePipsRow.Add(pip);
                }
            }

            _fuseWrap.style.display = DisplayStyle.Flex;
        }

        private static string ShortName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "Oyuncu";
            return name.Length <= 8 ? name : name.Substring(0, 7) + "…";
        }

        private void MaybePlayDoorKickBurst(ClientMatchState previous, ClientMatchState current)
        {
            if (Application.isBatchMode || previous == null || current == null) return;
            if (previous.Phase != TurnPhase.StartOfTurnPrep ||
                current.Phase is not (TurnPhase.KickOpenTheDoor or TurnPhase.CombatSubflow))
                return;

            var burst = new VisualElement { pickingMode = PickingMode.Ignore };
            burst.AddToClassList("door-kick-burst");
            var glowTex = TableArt.CombatTexture("StrengthGlow");
            if (glowTex != null) burst.style.backgroundImage = new StyleBackground(glowTex);

            var leftChunk = TableArt.CombatTexture("DoorExplode_TopLeft");
            if (leftChunk != null)
            {
                var lc = new Image { image = leftChunk, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                lc.AddToClassList("door-burst-chunk-left");
                burst.Add(lc);
            }
            var rightChunk = TableArt.CombatTexture("DoorExplode_TopRight");
            if (rightChunk != null)
            {
                var rc = new Image { image = rightChunk, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
                rc.AddToClassList("door-burst-chunk-right");
                burst.Add(rc);
            }

            _motion.Add(burst);
            int frame = 0;
            int totalFrames = GameSettings.FastAnimations ? 5 : 10;
            IVisualElementScheduledItem anim = null;
            anim = burst.schedule.Execute(() =>
            {
                frame++;
                float t = Mathf.Clamp01(frame / (float)totalFrames);
                float sc = Mathf.Lerp(0.65f, 1.45f, t);
                burst.style.scale = new Scale(new Vector3(sc, sc, 1f));
                burst.style.opacity = 1f - t;
                if (frame >= totalFrames)
                {
                    anim?.Pause();
                    burst.RemoveFromHierarchy();
                }
            }).Every(24);
        }

        private void AnimateCardParabolicArc(VisibleCard card, string source, string destination, bool hidden, CardDeckType kind)
        {
            VisualElement token;
            if (hidden)
            {
                token = TableArt.CardBack(kind);
            }
            else
            {
                CardDefinition def = _definition(card);
                var face = new VisualElement { pickingMode = PickingMode.Ignore };
                face.AddToClassList("card-face");
                var frameTex = TableArt.CardFrame(def);
                if (frameTex != null) face.style.backgroundImage = new StyleBackground(frameTex);
                PopulatePhysicalCard(face, def, card.CardId, 6.5f, 5f, 5.5f);
                token = face;
            }

            token.AddToClassList("moving-card");
            token.pickingMode = PickingMode.Ignore;
            token.style.opacity = 0;
            _motion.Add(token);

            if (Application.isBatchMode)
            {
                token.schedule.Execute(() => token.RemoveFromHierarchy()).StartingIn(30);
                return;
            }

            _motion.schedule.Execute(() =>
            {
                var from = _mount.Q(source);
                var to = _mount.Q(destination);
                if (from == null || to == null || token.parent == null)
                {
                    token.RemoveFromHierarchy();
                    return;
                }

                Vector2 start = _motion.WorldToLocal(from.worldBound.center);
                Vector2 end = _motion.WorldToLocal(to.worldBound.center);
                Vector2 delta = end - start;
                Vector2 mid = (start + end) * 0.5f;
                float arcHeight = Mathf.Clamp(delta.magnitude * 0.18f, 28f, 76f);
                Vector2 control = mid + new Vector2(0f, -arcHeight);
                float startTilt = delta.x >= 0f ? -10f : 10f;

                int steps = GameSettings.FastAnimations ? 6 : 14;
                long intervalMs = GameSettings.FastAnimations ? 18 : 24;
                int step = 0;

                token.style.left = start.x - 38f;
                token.style.top = start.y - 58f;
                token.style.opacity = 1f;

                IVisualElementScheduledItem flight = null;
                flight = token.schedule.Execute(() =>
                {
                    step++;
                    float t = Mathf.Clamp01(step / (float)steps);
                    float ease = 1f - (1f - t) * (1f - t);
                    float inv = 1f - ease;

                    Vector2 pos = inv * inv * start + 2f * inv * ease * control + ease * ease * end;
                    float elevation = 1f + Mathf.Sin(ease * Mathf.PI) * 0.14f;
                    float angle = Mathf.Lerp(startTilt, 0f, ease);

                    token.style.translate = new Translate(pos.x - start.x, pos.y - start.y);
                    token.style.scale = new Scale(new Vector3(elevation, elevation, 1f));
                    token.style.rotate = new Rotate(Angle.Degrees(angle));

                    if (step >= steps)
                    {
                        flight?.Pause();
                        token.RemoveFromHierarchy();
                    }
                }).Every(intervalMs);
            }).StartingIn(20);
        }

        private void ResetJuiceAndFuse()
        {
            _lastFuseSeatMask = -1;
            _lastFuseSeatCount = -1;
            _lastFuseFighterHash = -1;
            if (_fuseWrap != null) _fuseWrap.style.display = DisplayStyle.None;
            _fusePipsRow?.Clear();
        }
    }
}
