using UnityEditor;
using UnityEngine;

namespace IoTLab.Editor
{
    /// <summary>
    /// When Play starts, says in the Console if the Editor is not set up to use the Quest through Quest Link. Without that setup the
    /// lab runs in simulated VR (two controllers that follow the mouse) instead of in the headset.
    /// It only reads the settings. The menu "IoT Lab > Meta Quest 3 > Configure Project" changes them.
    /// </summary>
    [InitializeOnLoad]
    public static class QuestPlayCheck
    {
        static QuestPlayCheck()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredPlayMode) return;
            if (QuestSetup.IsPcXrConfigured()) return;

            Debug.Log("Meta Quest: o OpenXR ainda não está ativado para o Editor no PC, então o Play não usa o headset. " +
                      "Rode IoT Lab > Meta Quest 3 > Configure Project. Depois conecte o Quest pelo Quest Link e torne o Meta Quest Link o " +
                      "runtime OpenXR ativo. Sem headset, o Play mostra o VR simulado.");
        }
    }
}
