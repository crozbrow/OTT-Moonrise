using OttMoonrise.Movement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace OttMoonrise.Combat
{
    [DefaultExecutionOrder(-100)]
    public sealed class ClassArena2D : MonoBehaviour
    {
        [SerializeField] private CharacterClass defaultClass;
        [SerializeField] private Transform spawn;
        [SerializeField] private SmoothCameraFollow2D cameraFollow;
        [SerializeField] private CombatHud2D combatHud;
        [SerializeField] private DashTrainingHud dashHud;
        [SerializeField] private TrainingEnemy2D[] enemies;
        [SerializeField] private Button returnButton;
        public CharacterClass CurrentClass { get; private set; }
        public PlayerCombat2D Player { get; private set; }

        private void Awake()
        {
            CurrentClass = ClassSelection2D.SelectedClass ?? defaultClass;
            Player = Instantiate(CurrentClass.playerPrefab, spawn.position, spawn.rotation);
            Player.name = CurrentClass.displayName;
            var health = Player.GetComponent<DamageReceiver2D>();
            cameraFollow.Follow(Player.transform);
            combatHud.Bind(Player, health, CurrentClass);
            dashHud.Bind(Player.GetComponent<PlayerMotor2D>(), health);
            foreach (TrainingEnemy2D enemy in enemies)
                enemy.BindTarget(health);
            returnButton.onClick.AddListener(ReturnToSelection);
        }

        public void ReturnToSelection()
        {
            if (!returnButton.interactable)
                return;
            returnButton.interactable = false;
            SceneManager.LoadSceneAsync("ClassSelection");
        }
    }
}
