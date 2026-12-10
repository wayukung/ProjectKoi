using UnityEngine;
using UnityEngine.SceneManagement;

namespace KoiGame.UI
{
    public class MainMenu : MonoBehaviour
    {
        private void OnGUI()
        {
            var style = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = Mathf.Max(20, Mathf.RoundToInt(Screen.height * 0.045f))
            };
            style.normal.textColor = Color.white;

            if (GUI.Button(new Rect(0, 0, Screen.width, Screen.height), "CLICK TO START", style))
            {
                SceneManager.LoadScene("SampleScene");
            }
        }
    }
}
