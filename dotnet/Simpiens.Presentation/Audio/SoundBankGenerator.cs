using System;

namespace Simpiens.Presentation.Audio
{
    /// <summary>
    /// Deterministic procedural 16-bit mono PCM synthesizer for every <see cref="SoundId"/> (Epic AUDIO, AUD-1).
    /// Runs completely engine-free at 22,050 Hz so KNI and MonoGame play identical tactile SFX and seamless ambient loops
    /// without external binary audio assets.
    /// </summary>
    public static class SoundBankGenerator
    {
        public const int SampleRate = 22050;
        public const int AmbientLoopSeconds = 4;
        private const float CrossfadeSeconds = 0.50f;
        private const float MaxPeak = 0.94f;
        private const float TwoPi = MathF.PI * 2f;

        /// <summary>Generates deterministic 16-bit signed little-endian mono PCM bytes for <paramref name="id"/>.</summary>
        public static byte[] GeneratePcm(SoundId id)
        {
            float[] samples = id switch
            {
                SoundId.AmbientCaveWind => SynthesizeAmbientCaveWind(),
                SoundId.AmbientHearthCrackle => SynthesizeAmbientHearthCrackle(),
                SoundId.AmbientTavernEvening => SynthesizeAmbientTavernEvening(),
                SoundId.AmbientWorkshopHum => SynthesizeAmbientWorkshopHum(),
                SoundId.UiClick => SynthesizeUiClick(),
                SoundId.UiWindowOpen => SynthesizeUiWindowOpen(),
                SoundId.UiWindowClose => SynthesizeUiWindowClose(),
                SoundId.UiSliderTick => SynthesizeUiSliderTick(),
                SoundId.UiCoin => SynthesizeUiCoin(),
                SoundId.UiParchment => SynthesizeUiParchment(),
                SoundId.UiPause => SynthesizeUiPause(),
                SoundId.UiAlert => SynthesizeUiAlert(),
                SoundId.TradeCoins => SynthesizeTradeCoins(),
                SoundId.MinePick => SynthesizeMinePick(),
                SoundId.ForageRustle => SynthesizeForageRustle(),
                SoundId.ForgeHammer => SynthesizeForgeHammer(),
                SoundId.StillBubble => SynthesizeStillBubble(),
                SoundId.StationBuild => SynthesizeStationBuild(),
                SoundId.CaravanBell => SynthesizeCaravanBell(),
                SoundId.HealChime => SynthesizeHealChime(),
                SoundId.FootstepSoft => SynthesizeFootstepSoft(),
                SoundId.DoorWood => SynthesizeDoorWood(),
                SoundId.MeleeSwing => SynthesizeMeleeSwing(),
                SoundId.MeleeHit => SynthesizeMeleeHit(),
                SoundId.BowLoose => SynthesizeBowLoose(),
                SoundId.SpitLaunch => SynthesizeSpitLaunch(),
                SoundId.CreatureSlain => SynthesizeCreatureSlain(),
                SoundId.BossSlam => SynthesizeBossSlam(),
                SoundId.StingCrisis => SynthesizeStingCrisis(),
                SoundId.StingNemesis => SynthesizeStingNemesis(),
                SoundId.StingMilestone => SynthesizeStingMilestone(),
                SoundId.StingMasterpiece => SynthesizeStingMasterpiece(),
                _ => SynthesizeUiClick(),
            };
            bool isLoop = AudioSpecs.Get(id).IsLoop;
            return EncodePcm16(samples, isLoop);
        }

        private static byte[] EncodePcm16(float[] samples, bool isLoop)
        {
            if (!isLoop && samples.Length > 16)
            {
                // Apply a short raised-cosine tail fade-out so every one-shot terminates cleanly at 0 without end clicks.
                int fadeLen = Math.Min(Ms(8), samples.Length / 4);
                int start = samples.Length - fadeLen;
                for (int i = 0; i < fadeLen; i++)
                {
                    float u = (float)i / fadeLen;
                    float w = 0.5f * (1f + MathF.Cos(u * MathF.PI));
                    samples[start + i] *= w;
                }
            }
            float peak = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                float s = samples[i];
                if (!float.IsFinite(s)) s = 0f;
                float a = MathF.Abs(s);
                if (a > peak) peak = a;
            }
            float scale = peak > MaxPeak ? MaxPeak / peak : 1f;
            var pcm = new byte[samples.Length * 2];
            for (int i = 0; i < samples.Length; i++)
            {
                float clamped = Math.Clamp((float.IsFinite(samples[i]) ? samples[i] : 0f) * scale, -1f, 1f);
                short s16 = (short)Math.Clamp((int)MathF.Round(clamped * 32767f), short.MinValue, short.MaxValue);
                pcm[i * 2] = (byte)(s16 & 0xFF);
                pcm[i * 2 + 1] = (byte)((s16 >> 8) & 0xFF);
            }
            return pcm;
        }

        private static float[] MakeLoopBuffer(Action<float[], uint> fillStochastic, Action<float[]> addPeriodic = null)
        {
            int loopLen = SampleRate * AmbientLoopSeconds;
            int xfade = (int)(SampleRate * CrossfadeSeconds);
            var raw = new float[loopLen + xfade];
            fillStochastic(raw, 0x9E3779B9u);

            var loop = new float[loopLen];
            Array.Copy(raw, 0, loop, 0, loopLen);
            // Equal-power crossfade ONLY on stochastic/uncorrelated noise beds; integer-period harmonics are added after so they never bulge +3 dB at the seam.
            for (int i = 0; i < xfade; i++)
            {
                float t = (float)i / xfade;
                float fadeIn = MathF.Sin(t * (MathF.PI * 0.5f));
                float fadeOut = MathF.Cos(t * (MathF.PI * 0.5f));
                loop[i] = loop[i] * fadeIn + raw[loopLen + i] * fadeOut;
            }
            addPeriodic?.Invoke(loop);
            return loop;
        }

        private static float[] SynthesizeAmbientCaveWind() => MakeLoopBuffer((buf, seed) =>
        {
            uint rng = seed ^ 0x101u;
            float lp1 = 0f, lp2 = 0f, lpDrip = 0f;
            int nextDrip = SampleRate / 2;
            float dripPhase = 0f, dripFreq = 1280f;
            int dripAge = 99999;
            for (int i = 0; i < buf.Length; i++)
            {
                float t = (float)i / SampleRate;
                float white = NextSigned(ref rng);
                float swell = 0.65f + 0.35f * MathF.Sin(TwoPi * 0.5f * t);
                lp1 += 0.045f * (white - lp1);
                lp2 += 0.018f * (lp1 - lp2);
                float wind = lp2 * 4.2f * swell * 0.42f;

                if (i == nextDrip)
                {
                    dripAge = 0;
                    dripPhase = 0f;
                    dripFreq = 1120f + 420f * NextUnit(ref rng);
                    nextDrip = i + (int)(SampleRate * (0.9f + 1.1f * NextUnit(ref rng)));
                }
                float drip = 0f;
                if (dripAge < 3200)
                {
                    float dt = (float)dripAge / SampleRate;
                    float freq = dripFreq * (1f + 0.35f * (1f - MathF.Exp(-dt * 45f)));
                    dripPhase += TwoPi * freq / SampleRate;
                    float env = MathF.Exp(-dt * 28f) * MathF.Min(1f, dt / 0.004f);
                    lpDrip += 0.5f * (MathF.Sin(dripPhase) * env - lpDrip);
                    drip = lpDrip * 0.18f;
                    dripAge++;
                }
                buf[i] = wind + drip;
            }
        }, loop =>
        {
            for (int i = 0; i < loop.Length; i++)
            {
                float t = (float)i / SampleRate;
                loop[i] += 0.12f * MathF.Sin(TwoPi * 54f * t + 0.4f * MathF.Sin(TwoPi * 0.25f * t)) * 0.42f;
            }
        });

        private static float[] SynthesizeAmbientHearthCrackle() => MakeLoopBuffer((buf, seed) =>
        {
            uint rng = seed ^ 0x202u;
            float lpLow = 0f, crackleEnv = 0f, crackleNoiseLp = 0f;
            for (int i = 0; i < buf.Length; i++)
            {
                float t = (float)i / SampleRate;
                float white = NextSigned(ref rng);
                lpLow += 0.032f * (white - lpLow);
                float flame = lpLow * 2.8f * (0.75f + 0.25f * MathF.Sin(TwoPi * 1.5f * t));
                if (NextUnit(ref rng) < 0.0022f) crackleEnv = 0.55f + 0.45f * NextUnit(ref rng);
                crackleEnv *= 0.965f;
                float pop = white * crackleEnv;
                crackleNoiseLp += 0.35f * (pop - crackleNoiseLp);
                buf[i] = flame * 0.36f + (pop - crackleNoiseLp * 0.5f) * 0.42f;
            }
        }, loop =>
        {
            for (int i = 0; i < loop.Length; i++)
            {
                float t = (float)i / SampleRate;
                loop[i] += 0.07f * MathF.Sin(TwoPi * 96f * t) * 0.36f;
            }
        });

        private static float[] SynthesizeAmbientTavernEvening() => MakeLoopBuffer((buf, seed) =>
        {
            uint rng = seed ^ 0x303u;
            float bp1 = 0f, lp1 = 0f;
            int clinkTimer = 8000, clinkAge = 99999;
            float clinkFreq = 1650f;
            for (int i = 0; i < buf.Length; i++)
            {
                float t = (float)i / SampleRate;
                float white = NextSigned(ref rng);
                bp1 += 0.09f * (white - bp1);
                lp1 += 0.015f * (bp1 - lp1);
                float murmur = (bp1 - lp1) * 1.8f * (0.70f + 0.30f * MathF.Sin(TwoPi * 0.75f * t));

                if (i == clinkTimer)
                {
                    clinkAge = 0;
                    clinkFreq = 1480f + 380f * NextUnit(ref rng);
                    clinkTimer = i + (int)(SampleRate * (0.85f + 0.9f * NextUnit(ref rng)));
                }
                float clink = 0f;
                if (clinkAge < 2200)
                {
                    float ct = (float)clinkAge / SampleRate;
                    clink = (MathF.Sin(TwoPi * clinkFreq * ct) + 0.45f * MathF.Sin(TwoPi * (clinkFreq * 1.51f) * ct))
                        * MathF.Exp(-ct * 32f) * MathF.Min(1f, ct / 0.002f) * 0.14f;
                    clinkAge++;
                }
                buf[i] = murmur * 0.35f + clink;
            }
        }, loop =>
        {
            for (int i = 0; i < loop.Length; i++)
            {
                float t = (float)i / SampleRate;
                loop[i] += (0.55f * MathF.Sin(TwoPi * 220f * t) + 0.35f * MathF.Sin(TwoPi * 330f * t))
                    * 0.08f * (0.5f + 0.5f * MathF.Sin(TwoPi * 0.25f * t));
            }
        });

        private static float[] SynthesizeAmbientWorkshopHum() => MakeLoopBuffer((buf, seed) =>
        {
            uint rng = seed ^ 0x404u;
            float lp = 0f;
            for (int i = 0; i < buf.Length; i++)
            {
                float t = (float)i / SampleRate;
                float bellows = 0.55f + 0.45f * MathF.Sin(TwoPi * 1.0f * t);
                float white = NextSigned(ref rng);
                lp += 0.055f * (white - lp);
                buf[i] = lp * 2.4f * bellows * 0.34f;
            }
        }, loop =>
        {
            for (int i = 0; i < loop.Length; i++)
            {
                float t = (float)i / SampleRate;
                float bellows = 0.55f + 0.45f * MathF.Sin(TwoPi * 1.0f * t);
                loop[i] += (0.28f * MathF.Sin(TwoPi * 72f * t) + 0.12f * MathF.Sin(TwoPi * 144f * t)) * (0.7f + 0.3f * bellows) * 0.34f;
            }
        });

        private static float[] SynthesizeUiClick()
        {
            int n = Ms(48);
            var buf = new float[n];
            uint rng = 0x11A1u;
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float freq = 860f - 440f * MathF.Min(1f, t / 0.03f);
                phase += TwoPi * freq / SampleRate;
                float env = MathF.Exp(-t * 95f) * MathF.Min(1f, t / 0.002f);
                float noise = NextSigned(ref rng) * MathF.Exp(-t * 160f) * 0.35f;
                buf[i] = (MathF.Sin(phase) * 0.7f + noise) * env * 0.8f;
            }
            return buf;
        }

        private static float[] SynthesizeUiWindowOpen()
        {
            int n = Ms(135);
            var buf = new float[n];
            float p1 = 0f, p2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float u = (float)i / n;
                p1 += TwoPi * (280f + 160f * u) / SampleRate;
                p2 += TwoPi * (560f + 240f * u) / SampleRate;
                float env = MathF.Sin(u * MathF.PI) * MathF.Exp(-t * 14f);
                buf[i] = (MathF.Sin(p1) * 0.65f + MathF.Sin(p2) * 0.35f) * env * 0.72f;
            }
            return buf;
        }

        private static float[] SynthesizeUiWindowClose()
        {
            int n = Ms(105);
            var buf = new float[n];
            float p1 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float u = (float)i / n;
                p1 += TwoPi * (480f - 230f * u) / SampleRate;
                float env = MathF.Exp(-t * 28f) * MathF.Min(1f, t / 0.003f);
                buf[i] = MathF.Sin(p1) * env * 0.65f;
            }
            return buf;
        }

        private static float[] SynthesizeUiSliderTick()
        {
            int n = Ms(28);
            var buf = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float env = MathF.Exp(-t * 140f) * MathF.Min(1f, t / 0.001f);
                buf[i] = (MathF.Sin(TwoPi * 980f * t) + 0.4f * MathF.Sin(TwoPi * 1480f * t)) * env * 0.55f;
            }
            return buf;
        }

        private static float[] SynthesizeUiCoin() => CoinChime(0x19C0u, 2, 1780f, 180);

        private static float[] SynthesizeUiParchment()
        {
            int n = Ms(175);
            var buf = new float[n];
            uint rng = 0x5522u;
            float bp = 0f, lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float white = NextSigned(ref rng);
                bp += 0.24f * (white - bp);
                lp += 0.05f * (bp - lp);
                float env = MathF.Sin(u * MathF.PI) * (0.75f + 0.25f * MathF.Sin(u * TwoPi * 2f));
                buf[i] = (bp - lp) * env * 1.4f;
            }
            return buf;
        }

        private static float[] SynthesizeUiPause()
        {
            int n = Ms(120);
            var buf = new float[n];
            int second = Ms(48);
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float e1 = MathF.Exp(-t * 58f) * MathF.Min(1f, t / 0.002f);
                float s = MathF.Sin(TwoPi * 520f * t) * e1;
                if (i >= second)
                {
                    float t2 = (float)(i - second) / SampleRate;
                    float e2 = MathF.Exp(-t2 * 52f) * MathF.Min(1f, t2 / 0.002f);
                    s += MathF.Sin(TwoPi * 660f * t2) * e2 * 0.85f;
                }
                buf[i] = s * 0.6f;
            }
            return buf;
        }

        private static float[] SynthesizeUiAlert()
        {
            int n = Ms(240);
            var buf = new float[n];
            int split = Ms(90);
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float e1 = MathF.Exp(-t * 20f) * MathF.Min(1f, t / 0.005f);
                float s = (MathF.Sin(TwoPi * 587.33f * t) + 0.35f * MathF.Sin(TwoPi * 1174.66f * t)) * e1 * 0.55f;
                if (i >= split)
                {
                    float t2 = (float)(i - split) / SampleRate;
                    float e2 = MathF.Exp(-t2 * 16f) * MathF.Min(1f, t2 / 0.005f);
                    s += (MathF.Sin(TwoPi * 880f * t2) + 0.35f * MathF.Sin(TwoPi * 1760f * t2)) * e2 * 0.62f;
                }
                buf[i] = s;
            }
            return buf;
        }

        private static float[] SynthesizeTradeCoins() => CoinChime(0x74ADu, 3, 1620f, 265);

        private static float[] SynthesizeMinePick()
        {
            int n = Ms(230);
            var buf = new float[n];
            uint rng = 0x319Eu;
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float ring = (MathF.Sin(TwoPi * 2180f * t) * 0.55f + MathF.Sin(TwoPi * 3340f * t) * 0.35f) * MathF.Exp(-t * 24f);
                float body = MathF.Sin(TwoPi * 320f * t) * MathF.Exp(-t * 48f) * 0.5f;
                lp += 0.35f * (NextSigned(ref rng) - lp);
                float rock = lp * MathF.Exp(-t * 36f) * 0.6f;
                float attack = MathF.Min(1f, t / 0.0015f);
                buf[i] = (ring + body + rock) * attack * 0.78f;
            }
            return buf;
        }

        private static float[] SynthesizeForageRustle()
        {
            int n = Ms(210);
            var buf = new float[n];
            uint rng = 0xF024u;
            float bp = 0f, lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                bp += 0.30f * (NextSigned(ref rng) - bp);
                lp += 0.06f * (bp - lp);
                float pulse = 0.5f + 0.5f * MathF.Sin(u * TwoPi * 2.5f);
                float env = MathF.Sin(u * MathF.PI) * pulse;
                buf[i] = (bp - lp) * env * 1.15f;
            }
            return buf;
        }

        private static float[] SynthesizeForgeHammer()
        {
            int n = Ms(440);
            var buf = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float attack = MathF.Min(1f, t / 0.002f);
                float anvil = (MathF.Sin(TwoPi * 760f * t) * 0.55f
                    + MathF.Sin(TwoPi * 1495f * t) * 0.42f
                    + MathF.Sin(TwoPi * 2280f * t) * 0.28f) * MathF.Exp(-t * 8.5f);
                float hammer = MathF.Sin(TwoPi * 175f * t) * MathF.Exp(-t * 42f) * 0.55f;
                buf[i] = (anvil + hammer) * attack * 0.80f;
            }
            return buf;
        }

        private static float[] SynthesizeStillBubble()
        {
            int n = Ms(270);
            var buf = new float[n];
            AddBubble(buf, 0, Ms(110), 340f, 760f, 0.72f);
            AddBubble(buf, Ms(125), Ms(250), 420f, 890f, 0.58f);
            return buf;
        }

        private static float[] SynthesizeStationBuild()
        {
            int n = Ms(280);
            var buf = new float[n];
            uint rng = 0x57B1u;
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float freq = 145f - 60f * MathF.Min(1f, t * 8f);
                phase += TwoPi * freq / SampleRate;
                float thud = MathF.Sin(phase) * MathF.Exp(-t * 18f);
                float snap = NextSigned(ref rng) * MathF.Exp(-t * 55f) * 0.42f;
                buf[i] = (thud * 0.75f + snap) * MathF.Min(1f, t / 0.002f);
            }
            return buf;
        }

        private static float[] SynthesizeCaravanBell()
        {
            int n = Ms(660);
            var buf = new float[n];
            AddBellStrike(buf, 0, 660f, 0.75f);
            AddBellStrike(buf, Ms(210), 784f, 0.65f);
            return buf;
        }

        private static float[] SynthesizeHealChime()
        {
            int n = Ms(420);
            var buf = new float[n];
            float[] notes = { 523.25f, 659.25f, 783.99f };
            for (int k = 0; k < notes.Length; k++)
            {
                int start = k * Ms(85);
                for (int i = start; i < n; i++)
                {
                    float t = (float)(i - start) / SampleRate;
                    float env = MathF.Exp(-t * 9f) * MathF.Min(1f, t / 0.006f);
                    buf[i] += MathF.Sin(TwoPi * notes[k] * t) * env * 0.34f;
                }
            }
            return buf;
        }

        private static float[] SynthesizeFootstepSoft()
        {
            int n = Ms(62);
            var buf = new float[n];
            uint rng = 0x7007u;
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                lp += 0.09f * (NextSigned(ref rng) - lp);
                float thud = MathF.Sin(TwoPi * 115f * t) * MathF.Exp(-t * 70f) * 0.45f;
                buf[i] = (lp * 1.6f * MathF.Exp(-t * 58f) + thud) * MathF.Min(1f, t / 0.004f) * 0.55f;
            }
            return buf;
        }

        private static float[] SynthesizeDoorWood()
        {
            int n = Ms(200);
            var buf = new float[n];
            int latchStart = (int)(n * 0.72f);
            float creakPhase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float u = (float)i / n;
                float creakFreq = 190f + 75f * MathF.Sin(u * MathF.PI);
                creakPhase += TwoPi * creakFreq / SampleRate;
                float creak = MathF.Sin(creakPhase) * MathF.Exp(-t * 15f);
                float latch = 0f;
                if (i >= latchStart)
                {
                    float lt = (float)(i - latchStart) / SampleRate;
                    latch = MathF.Sin(TwoPi * 130f * lt) * MathF.Exp(-lt * 65f) * MathF.Min(1f, lt / 0.003f);
                }
                buf[i] = (creak * 0.55f + latch * 0.5f) * MathF.Min(1f, t / 0.005f);
            }
            return buf;
        }

        private static float[] SynthesizeMeleeSwing()
        {
            int n = Ms(145);
            var buf = new float[n];
            uint rng = 0x5219u;
            float bp = 0f, lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                float white = NextSigned(ref rng);
                float cut = 0.28f - 0.18f * u;
                bp += cut * (white - bp);
                lp += (cut * 0.35f) * (bp - lp);
                float env = MathF.Sin(u * MathF.PI);
                buf[i] = (bp - lp) * env * 1.35f;
            }
            return buf;
        }

        private static float[] SynthesizeMeleeHit()
        {
            int n = Ms(160);
            var buf = new float[n];
            uint rng = 0x8175u;
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float freq = 185f - 115f * MathF.Min(1f, t / 0.08f);
                phase += TwoPi * freq / SampleRate;
                float punch = MathF.Sin(phase) * MathF.Exp(-t * 24f);
                float snap = NextSigned(ref rng) * MathF.Exp(-t * 62f) * 0.48f;
                buf[i] = (punch * 0.85f + snap) * MathF.Min(1f, t / 0.0015f);
            }
            return buf;
        }

        private static float[] SynthesizeBowLoose()
        {
            int n = Ms(170);
            var buf = new float[n];
            uint rng = 0xB011u;
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                phase += TwoPi * (430f - 165f * MathF.Min(1f, t / 0.12f)) / SampleRate;
                float twang = (MathF.Sin(phase) + 0.35f * MathF.Sin(phase * 2f)) * MathF.Exp(-t * 22f);
                float air = NextSigned(ref rng) * MathF.Exp(-t * 48f) * 0.28f;
                buf[i] = (twang * 0.72f + air) * MathF.Min(1f, t / 0.002f);
            }
            return buf;
        }

        private static float[] SynthesizeSpitLaunch()
        {
            int n = Ms(165);
            var buf = new float[n];
            uint rng = 0x5917u;
            float bp = 0f, phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float u = (float)i / n;
                phase += TwoPi * (540f - 320f * u) / SampleRate;
                bp += 0.22f * (NextSigned(ref rng) - bp);
                float env = MathF.Exp(-t * 18f) * MathF.Min(1f, t / 0.003f);
                buf[i] = (bp * 0.8f + MathF.Sin(phase) * 0.45f) * env;
            }
            return buf;
        }

        private static float[] SynthesizeCreatureSlain()
        {
            int n = Ms(320);
            var buf = new float[n];
            uint rng = 0xDEADu;
            float lp = 0f, phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                phase += TwoPi * (210f - 140f * MathF.Min(1f, t / 0.26f)) / SampleRate;
                lp += 0.14f * (NextSigned(ref rng) - lp);
                float env = MathF.Exp(-t * 11f) * MathF.Min(1f, t / 0.003f);
                buf[i] = (MathF.Sin(phase) * 0.65f + lp * 0.9f) * env;
            }
            return buf;
        }

        private static float[] SynthesizeBossSlam()
        {
            int n = Ms(520);
            var buf = new float[n];
            uint rng = 0xB055u;
            float lp = 0f, phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                phase += TwoPi * (98f - 60f * MathF.Min(1f, t / 0.28f)) / SampleRate;
                lp += 0.10f * (NextSigned(ref rng) - lp);
                float sub = (MathF.Sin(phase) + 0.40f * MathF.Sin(phase * 2f)) * MathF.Exp(-t * 6.5f);
                float debris = lp * MathF.Exp(-t * 9.5f) * 1.1f;
                buf[i] = (sub * 0.85f + debris * 0.55f) * MathF.Min(1f, t / 0.003f);
            }
            return buf;
        }

        private static float[] SynthesizeStingCrisis()
        {
            int n = Ms(680);
            var buf = new float[n];
            float[] notes = { 220f, 329.63f, 349.23f };
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float env = MathF.Min(1f, t / 0.025f) * MathF.Exp(-t * 4.2f);
                float chord = 0f;
                for (int k = 0; k < notes.Length; k++)
                    chord += MathF.Sin(TwoPi * notes[k] * t) * 0.30f;
                buf[i] = chord * env;
            }
            return buf;
        }

        private static float[] SynthesizeStingNemesis()
        {
            int n = Ms(800);
            var buf = new float[n];
            float[] notes = { 146.83f, 220f, 207.65f };
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float env = MathF.Min(1f, t / 0.04f) * MathF.Exp(-t * 3.4f);
                float chord = 0f;
                for (int k = 0; k < notes.Length; k++)
                    chord += (MathF.Sin(TwoPi * notes[k] * t) + 0.25f * MathF.Sin(TwoPi * notes[k] * 2f * t)) * 0.26f;
                buf[i] = chord * env;
            }
            return buf;
        }

        private static float[] SynthesizeStingMilestone()
        {
            int n = Ms(700);
            var buf = new float[n];
            int split = Ms(160);
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float e1 = MathF.Min(1f, t / 0.015f) * MathF.Exp(-t * 6.0f);
                float s = (MathF.Sin(TwoPi * 440f * t) + 0.3f * MathF.Sin(TwoPi * 880f * t)) * e1 * 0.38f;
                if (i >= split)
                {
                    float t2 = (float)(i - split) / SampleRate;
                    float e2 = MathF.Min(1f, t2 / 0.015f) * MathF.Exp(-t2 * 4.5f);
                    s += (MathF.Sin(TwoPi * 659.25f * t2) + 0.3f * MathF.Sin(TwoPi * 1318.5f * t2)) * e2 * 0.45f;
                }
                buf[i] = s;
            }
            return buf;
        }

        private static float[] SynthesizeStingMasterpiece()
        {
            int n = Ms(900);
            var buf = new float[n];
            float[] notes = { 523.25f, 659.25f, 783.99f, 1046.50f };
            for (int k = 0; k < notes.Length; k++)
            {
                int start = k * Ms(95);
                for (int i = start; i < n; i++)
                {
                    float t = (float)(i - start) / SampleRate;
                    float env = MathF.Min(1f, t / 0.012f) * MathF.Exp(-t * 3.8f);
                    buf[i] += (MathF.Sin(TwoPi * notes[k] * t) + 0.25f * MathF.Sin(TwoPi * notes[k] * 2f * t)) * env * 0.28f;
                }
            }
            return buf;
        }

        private static float[] CoinChime(uint seed, int hits, float baseFreq, int totalMs)
        {
            int n = Ms(totalMs);
            var buf = new float[n];
            uint rng = seed;
            int step = n / Math.Max(1, hits + 1);
            for (int k = 0; k < hits; k++)
            {
                int start = k * step;
                float f = baseFreq * (1f + 0.19f * k) + 80f * NextUnit(ref rng);
                for (int i = start; i < n; i++)
                {
                    float t = (float)(i - start) / SampleRate;
                    float env = MathF.Exp(-t * 22f) * MathF.Min(1f, t / 0.002f);
                    buf[i] += (MathF.Sin(TwoPi * f * t) + 0.45f * MathF.Sin(TwoPi * f * 1.505f * t)) * env * 0.42f;
                }
            }
            return buf;
        }

        private static void AddBubble(float[] buf, int start, int end, float f0, float f1, float gain)
        {
            int limit = Math.Min(end, buf.Length);
            int span = Math.Max(1, limit - start);
            float phase = 0f;
            for (int i = start; i < limit; i++)
            {
                float u = (float)(i - start) / span;
                float f = f0 + (f1 - f0) * u * u;
                phase += TwoPi * f / SampleRate;
                float env = MathF.Sin(u * MathF.PI);
                buf[i] += MathF.Sin(phase) * env * gain;
            }
        }

        private static void AddBellStrike(float[] buf, int start, float f, float gain)
        {
            for (int i = start; i < buf.Length; i++)
            {
                float t = (float)(i - start) / SampleRate;
                float env = MathF.Exp(-t * 6.5f) * MathF.Min(1f, t / 0.002f);
                float tone = MathF.Sin(TwoPi * f * t) * 0.55f
                    + MathF.Sin(TwoPi * f * 2.01f * t) * 0.30f
                    + MathF.Sin(TwoPi * f * 2.98f * t) * 0.20f;
                buf[i] += tone * env * gain;
            }
        }

        private static int Ms(int milliseconds) => (SampleRate * milliseconds) / 1000;

        private static float NextUnit(ref uint state)
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            return (state & 0x00FFFFFFu) / 16777215f;
        }

        private static float NextSigned(ref uint state) => NextUnit(ref state) * 2f - 1f;
    }
}
