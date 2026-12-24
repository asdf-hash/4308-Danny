using System;
using SkiSafe;
using UnityEngine;

namespace SlopeSmart
{
    /// <summary>Gear Up dressing: drops, returns, DONE, the Little-tier pair rounds and the finale.</summary>
    public partial class GearUpLesson
    {
        bool[] worn, tried;
        int wrongTries;
        bool doneArmed, finishing;
        bool gearReady;   // the cards are out (only once the instructor has finished talking)
        static readonly int[] NoCards = new int[0];
        // Little tier
        int pairIndex, pairsRightFirstTry;
        bool pairWrong;
        readonly StrongHint gearHint = new StrongHint();   // 2 wrong drops since the last right one: hint really hard
        float nextPairAt = -1f;

        static int IndexOf(string id) => Array.FindIndex(GearItems.All, g => g.id == id);
        bool Little => Tier == AgeTier.Little;

        int WornGoodCount()
        {
            int c = 0;
            for (int i = 0; i < GearItems.All.Length; i++) if (worn[i] && GearItems.All[i].good) c++;
            return c;
        }

        void StartDressing()
        {
            int n = GearItems.All.Length;
            worn = new bool[n];
            tried = new bool[n];
            wrongTries = 0;
            doneArmed = finishing = false;
            pairIndex = pairsRightFirstTry = 0;
            pairWrong = false;
            nextPairAt = -1f;

            ShowPip(false);
            ShowCorner(true);
            dressSkier.gameObject.SetActive(true);
            if (skierSpot != null) dressSkier.SetPositionAndRotation(skierSpot.position, skierSpot.rotation);
            outfit.ResetPlain();   // start in a plain base layer
            outfit.Wave();
            AnimateDressSkier();
            GearItems.RandomizeTints();

            var rack = GearUpRules.RackAtStart(Tier);
            var order = Shuffled(rack);
            world?.Activate();
            gearReady = false;
            world?.Show(NoCards);
            ui.ShowDress(order, world != null);
            ui.SetDoneVisible(false);

            if (Little)
            {
                // the skier already wears what has no "bad twin"; the kid picks from one pair at a time
                foreach (var id in GearUpRules.Unpaired())
                {
                    int i = IndexOf(id);
                    worn[i] = true;
                    outfit.Equip(GearItems.All[i]);
                    ui.MarkWorn(i);
                }
                ui.SetWornCount(WornGoodCount());
                Say("gearup.coach.intro.little", AskPair);
            }
            else
            {
                Say("gearup.coach.intro.big");
                AfterTalk(() => { world?.Show(order); ui.SetDoneVisible(true); gearReady = true; });
            }
        }

        static int[] Shuffled(System.Collections.Generic.List<string> ids)
        {
            var order = new int[ids.Count];
            for (int i = 0; i < order.Length; i++) order[i] = IndexOf(ids[i]);
            for (int i = order.Length - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                (order[i], order[j]) = (order[j], order[i]);
            }
            return order;
        }

        // ───────────── Little tier: one pair at a time ─────────────

        void AskPair()
        {
            if (!Flow.Is(LessonPhase.Play) || pairIndex >= GearUpRules.Pairs.Length) return;
            Log.State("lesson.gearup.pair", pairIndex == 0 ? "-" : GearUpRules.Pairs[pairIndex - 1].good, GearUpRules.Pairs[pairIndex].good);
            var p = GearUpRules.Pairs[pairIndex];
            Say(GearUpRules.PairKey(p.good));
            AfterTalk(() =>
            {
                world?.Show(Shuffled(new System.Collections.Generic.List<string> { p.good, p.bad }));
                gearReady = true;
            });
        }

        void ShowNextPair()
        {
            pairIndex++;
            pairWrong = false;
            gearHint.Reset();
            ui.CancelDrag();   // the old pair's cards go away, maybe under a finger
            Coach?.ClearCue();
            if (pairIndex >= GearUpRules.Pairs.Length) { EndDressing(); return; }
            gearReady = false;
            world?.Show(NoCards);
            AskPair();
        }

        /// <summary>After the explanation: point at the right card, unless the kid already moved on.</summary>
        void CueRightCard(int forPair)
        {
            if (!Flow.Is(LessonPhase.Play) || pairIndex != forPair || pairIndex >= GearUpRules.Pairs.Length) return;
            int good = IndexOf(GearUpRules.Pairs[pairIndex].good);
            if (worn[good]) return;
            var card = world?.CardOf(good);
            if (card != null && Coach != null) Coach.Cue(card, "gearup.coach.try_other");
            else Say("gearup.coach.try_other");
        }

        /// <summary>
        /// Strong hint (2nd wrong drop): the instructor points at and glows a card that belongs (Little: this pair's
        /// good card; Big: the first good item not worn yet) and says the hint line.
        /// </summary>
        void GiveGearHint(int forPair)
        {
            if (!Flow.Is(LessonPhase.Play)) return;
            int idx = -1;
            if (Little) { if (pairIndex == forPair && pairIndex < GearUpRules.Pairs.Length) idx = IndexOf(GearUpRules.Pairs[pairIndex].good); }
            else for (int i = 0; i < GearItems.All.Length && idx < 0; i++) if (GearItems.All[i].good && !worn[i]) idx = i;
            if (idx < 0 || worn[idx]) return;
            var card = world?.CardOf(idx);
            if (card != null) StrongHint.Give(card);
            else Say(StrongHint.LineKey);
        }

        // ───────────── drops ─────────────

        void HandleGearDrop(int idx)
        {
            if (!Flow.Is(LessonPhase.Play) || finishing || !gearReady || worn[idx] || tried[idx]) return;
            var item = GearItems.All[idx];
            var clip = item.good ? popClip : wrongClip;   // pop for gear that belongs, buzzer for red herrings
            if (clip != null) sfx.PlayOneShot(clip);
            Coach?.ClearCue();
            if (item.good)
            {
                gearHint.Reset();
                worn[idx] = true;
                ui.MarkWorn(idx);
                world?.MarkWorn(idx);
                ui.SetWornCount(WornGoodCount());
                outfit.FlyIn(item, ui.LastDropScreen, Cam);   // flies on, sparkles, appears on the skier
                if (Little)
                {
                    if (!pairWrong) pairsRightFirstTry++;
                    Say(GearUpRules.WhyKey(item.id));
                    nextPairAt = GameClock.Time + 1.6f;
                }
                else
                {
                    Tell(item.Why, true, 2.2f, GearUpRules.WhyKey(item.id));
                    doneArmed = false;
                    ui.SetDoneLabel(Loc.Get("ui.done"));
                }
            }
            else
            {
                tried[idx] = true;
                wrongTries++;
                pairWrong = true;
                ui.MarkRejected(idx);
                world?.MarkRejected(idx);
                outfit.Shake(item);
                if (!Little) Tell(Loc.Format("gearup.toast.wrong_penalty", item.Why, GearUpRules.WrongPenalty), false, 3.2f);
                int pair = pairIndex;
                bool strong = gearHint.RecordWrong();
                Action after = strong ? () => GiveGearHint(pair) : Little ? () => CueRightCard(pair) : (Action)null;
                if (Coach != null) Coach.Explain(GearUpRules.WhyKey(item.id), after);
                else after?.Invoke();
            }
        }

        /// <summary>Text on: toast. Text off: the instructor says <paramref name="key"/> instead (subtitle only if no voice).</summary>
        void Tell(string text, bool good, float seconds, string key = null)
        {
            if (ActiveProfile.TextOn) ui.GearToast(text, good, seconds);
            else if (key != null) Say(key);
        }

        void HandleGearDone()
        {
            if (!Flow.Is(LessonPhase.Play) || finishing) return;
            int missing = GearItems.GoodCount - WornGoodCount();
            if (missing > 0 && !doneArmed)
            {
                doneArmed = true;
                ui.SetDoneLabel(Loc.Get("gearup.finish_anyway"));
                string msg = missing == 1 ? Loc.Get("gearup.toast.missing_one") : Loc.Format("gearup.toast.missing_many", missing);
                ui.GearToast(msg, false, 3.4f);   // always shown: it explains the button change
                Say(missing == 1 ? "gearup.coach.missing_one" : "gearup.coach.missing_many");
                return;
            }
            EndDressing();
        }

        void EndDressing()
        {
            if (finishing) return;
            finishing = true;
            Coach?.ClearCue();
            Flow.Go(LessonPhase.Finale);
            outfit.Finale(() => StartCoroutine(ResultsAfterTalk()));
        }

        /// <summary>Results only once the instructor has finished talking (the card covered his last line).</summary>
        System.Collections.IEnumerator ResultsAfterTalk()
        {
            yield return WaitForCoach(FinaleTalkMax);
            if (Flow.Is(LessonPhase.Finale)) { finishing = false; Flow.Go(LessonPhase.Results); }
        }

        void TickPairs()
        {
            if (nextPairAt > 0 && GameClock.Time >= nextPairAt && !(Coach != null && Coach.IsTalking) && Flow.Is(LessonPhase.Play))
            {
                nextPairAt = -1f;
                ShowNextPair();
            }
        }

        /// <summary>Bob, sway and the outfit's hop / turn. LateUpdate: the outfit's coroutines (wiggle, finale spin) set
        /// Hop/YawOffset after Update, so applying them in Update showed each frame's value a frame late (uneven turn).</summary>
        void AnimateDressSkier()
        {
            if (skierSpot == null) return;
            float t = GameClock.Time;
            // idle bob, smooth at the bottom ((1 − cos)/2, same period as the old |sin|)
            dressSkier.position = skierSpot.position + Vector3.up * ((1f - Mathf.Cos(t * 4f)) * 0.02f + outfit.Hop);
            dressSkier.rotation = Quaternion.Euler(0, skierSpot.eulerAngles.y + Mathf.Sin(t * 0.9f) * 12f + outfit.YawOffset, 0);
        }
    }
}
