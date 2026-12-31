using UnityEngine;
using UnityEngine.SceneManagement;

namespace VRSchool.UI
{
    /// <summary>
    /// Opnieuw starten en stoppen, voor het pauzemenu en het eindscherm samen.
    /// Restart laadt Main opnieuw: terug naar het startscherm, alles staat weer op nul voor een nieuwe speler
    /// (verhaal, tutorialhints, lengte-ijking). Tijd en geluid worden eerst hersteld (het pauzemenu zet ze stil,
    /// het eindscherm dempt het geluid).
    /// </summary>
    public static class ExperienceControl
    {
        public static void Restart()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            AudioListener.volume = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        public static void Quit()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
