using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace OttMoonrise.Combat
{
    public sealed class ClassSelection2D : MonoBehaviour
    {
        [SerializeField] private CharacterClass[] classes;
        [SerializeField] private Button[] classButtons;
        [SerializeField] private Image[] cardBorders;
        [SerializeField] private Button enterButton;
        [SerializeField] private Text selectionLabel;
        private bool loading;

        public static CharacterClass SelectedClass { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSelection() => SelectedClass = null;

        private void Start()
        {
            for (int index = 0; index < classButtons.Length; index++)
            {
                int choice = index;
                classButtons[index].onClick.AddListener(() => Select(choice));
            }
            enterButton.onClick.AddListener(OpenArena);
            Refresh();
        }

        public void Select(int index)
        {
            if (loading || index < 0 || index >= classes.Length)
                return;
            SelectedClass = classes[index];
            Refresh();
        }

        public void OpenArena()
        {
            if (loading || SelectedClass == null)
                return;
            loading = true;
            enterButton.interactable = false;
            SceneManager.LoadSceneAsync("ClassArena");
        }

        private void Refresh()
        {
            for (int index = 0; index < classes.Length; index++)
                cardBorders[index].color = classes[index] == SelectedClass
                    ? classes[index].accent : new Color32(46, 61, 86, 255);
            enterButton.interactable = SelectedClass != null;
            selectionLabel.text = SelectedClass != null ? $"Selecionado · {SelectedClass.displayName}" : "Selecione uma classe";
        }
    }
}
