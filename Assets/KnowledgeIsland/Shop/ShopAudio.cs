using UnityEngine;

namespace KnowledgeIsland
{
    // Original synthesized sounds of the shop and the items (no downloaded audio): shop music loop,
    // purchase, coin, "not enough gold", equip, unlock, tab, and one sound per item effect.
    public static class ShopAudio
    {
        private static AudioClip music, buy, coin, fail, equip, unlock, tab, open;
        private static AudioClip clock, shield, shieldBreak, book, potion, crystal, crystalHit, charm;

        public static AudioClip Music => music ? music : music = Make("Shop music", new float[]
        {
            392, 493.88f, 587.33f, 493.88f, 523.25f, 659.25f, 587.33f, 0, 392, 440, 493.88f, 587.33f, 659.25f, 587.33f, 493.88f, 0,
            349.23f, 440, 523.25f, 440, 493.88f, 587.33f, 523.25f, 0, 392, 493.88f, 440, 392, 369.99f, 392, 440, 0
        }, .26f, Wave.Bell, .55f);
        public static AudioClip Buy => buy ? buy : buy = Make("Purchase", new float[] { 1046.5f, 1318.5f, 1568, 2093 }, .07f, Wave.Bell);
        public static AudioClip Coin => coin ? coin : coin = Make("Coin", new float[] { 1975.5f, 2637 }, .045f, Wave.Bell, .6f);
        public static AudioClip Fail => fail ? fail : fail = Make("Not enough gold", new float[] { 330, 262 }, .14f, Wave.Soft);
        public static AudioClip Equip => equip ? equip : equip = Make("Equip", new float[] { 523.25f, 783.99f, 1046.5f, 1567.98f, 2093 }, .06f, Wave.Bell);
        public static AudioClip Unlock => unlock ? unlock : unlock = Make("Outfit unlocked", new float[] { 392, 523.25f, 659.25f, 783.99f, 1046.5f, 1318.5f }, .09f, Wave.Bell);
        public static AudioClip Tab => tab ? tab : tab = Make("Tab", new float[] { 880, 1174.66f }, .035f, Wave.Soft, .7f);
        public static AudioClip Open => open ? open : open = Make("Shop bell", new float[] { 1318.5f, 1046.5f, 1318.5f, 1567.98f }, .09f, Wave.Bell);

        public static AudioClip Clock => clock ? clock : clock = Make("Clock", new float[] { 1760, 0, 1760, 0, 2349.3f }, .05f, Wave.Bell);
        public static AudioClip Shield => shield ? shield : shield = Make("Shield up", new float[] { 440, 554.37f, 659.25f, 880 }, .07f, Wave.Soft);
        public static AudioClip ShieldBreak => shieldBreak ? shieldBreak : shieldBreak = Make("Shield break", new float[] { 1200, 900, 600, 400 }, .05f, Wave.Buzzy, .7f);
        public static AudioClip Book => book ? book : book = Make("Book", new float[] { 659.25f, 783.99f, 987.77f, 1318.5f }, .08f, Wave.Bell, .8f);
        public static AudioClip Potion => potion ? potion : potion = Make("Potion", new float[] { 523.25f, 659.25f, 587.33f, 783.99f, 1046.5f }, .07f, Wave.Soft);
        public static AudioClip Crystal => crystal ? crystal : crystal = Make("Crystal charge", new float[] { 220, 330, 440, 660, 880, 1320 }, .06f, Wave.Soft);
        public static AudioClip CrystalHit => crystalHit ? crystalHit : crystalHit = Make("Crystal hit", new float[] { 1568, 784, 392, 196 }, .06f, Wave.Buzzy);
        public static AudioClip Charm => charm ? charm : charm = Make("Charm", new float[] { 783.99f, 1046.5f, 1318.5f, 1046.5f, 1567.98f }, .07f, Wave.Bell);

        public static AudioClip ForItem(ItemKind kind)
        {
            switch (kind)
            {
                case ItemKind.Clock: return Clock;
                case ItemKind.Shield: return Shield;
                case ItemKind.Book: return Book;
                case ItemKind.Potion: return Potion;
                case ItemKind.Crystal: return Crystal;
                default: return Charm;
            }
        }

        private enum Wave { Soft, Bell, Buzzy }

        private static AudioClip Make(string name, float[] notes, float beat, Wave wave, float gain = 1)
        {
            const int rate = 22050;
            int per = Mathf.RoundToInt(rate * beat);
            var samples = new float[per * notes.Length + rate / 10];
            for (int n = 0; n < notes.Length; n++)
            {
                if (notes[n] <= 0) continue;
                // bell notes ring a little longer than one beat
                int length = wave == Wave.Bell ? Mathf.Min(per * 3, samples.Length - n * per) : per;
                for (int i = 0; i < length; i++)
                {
                    float time = i / (float)rate;
                    float ph = 2 * Mathf.PI * notes[n] * time;
                    float env, v;
                    switch (wave)
                    {
                        case Wave.Bell:
                            env = Mathf.Min(1, time / .004f) * Mathf.Exp(-time * 9f);
                            v = .6f * Mathf.Sin(ph) + .25f * Mathf.Sin(ph * 2.01f) + .1f * Mathf.Sin(ph * 3.98f);
                            break;
                        case Wave.Buzzy:
                            env = Mathf.Min(1, time / .01f) * Mathf.Clamp01((beat - time) / .05f);
                            v = .4f * Mathf.Sign(Mathf.Sin(ph)) + .3f * Mathf.Sin(ph);
                            break;
                        default:
                            env = Mathf.Min(1, time / .012f) * Mathf.Clamp01((beat - time) / .06f);
                            v = .75f * Mathf.Sin(ph) + .15f * Mathf.Sin(ph * 2);
                            break;
                    }
                    samples[n * per + i] += v * env * gain * .8f;
                }
            }
            for (int i = 0; i < samples.Length; i++) samples[i] = Mathf.Clamp(samples[i], -1, 1);
            var clip = AudioClip.Create(name, samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
