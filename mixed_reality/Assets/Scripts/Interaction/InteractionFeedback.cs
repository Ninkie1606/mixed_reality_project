using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace VRSchool.Interaction
{
    /// <summary>
    /// Gedeelde feedback voor interacties: korte haptische puls op de controller die selecteert en een
    /// gesynthetiseerde klik (placeholder tot er echte audioclips zijn).
    /// </summary>
    public static class InteractionFeedback
    {
        static AudioClip click;

        public static void Haptic(SelectEnterEventArgs args, float amplitude = 0.3f, float duration = 0.08f)
            => Haptic(args?.interactorObject as Component, amplitude, duration);

        public static void Haptic(Component interactor, float amplitude = 0.3f, float duration = 0.08f)
        {
            if (interactor == null)
                return;
            var player = interactor.GetComponentInParent<HapticImpulsePlayer>();
            if (player != null)
                player.SendHapticImpulse(amplitude, duration);
        }

        public static void Click(Vector3 position, float volume = 0.5f)
        {
            if (click == null)
                click = MakeClick();
            AudioSource.PlayClipAtPoint(click, position, volume);
        }

        /// <summary>Haptiek + klik in één keer.</summary>
        public static void Feedback(SelectEnterEventArgs args, Vector3 position)
        {
            Haptic(args);
            Click(position);
        }

        static AudioClip MakeClick()
        {
            const int rate = 22050;
            var samples = new float[rate / 25];   // 40 ms
            var rng = new System.Random(7);
            for (var i = 0; i < samples.Length; i++)
            {
                var decay = 1f - (float)i / samples.Length;
                samples[i] = ((float)rng.NextDouble() * 2f - 1f) * decay * decay * 0.6f;
            }
            var clip = AudioClip.Create("VRSchool_Click", samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
