using BugOut.World;
using UnityEngine;

namespace BugOut.Interaction
{
    /// <summary>
    /// Interactive "GO UP" button inside the elevator cab.
    /// Left-clicking (via PlayerInteractor) ascends to the next level once unlocked.
    /// </summary>
    public class ElevatorButtonInteractable : MonoBehaviour, IInteractable
    {
        public ElevatorPortalController owner;
        private Renderer _renderer;
        private Material _mat;

        public bool CanInteract
        {
            get
            {
                if (owner == null || !owner.IsUnlocked || owner.IsAscending) return false;
                var player = GameObject.Find("Player_1stPerson");
                if (player == null) return false;
                // Must be physically standing inside the elevator cab to press GO UP
                Vector2 p = new Vector2(player.transform.position.x, player.transform.position.z);
                Vector2 c = new Vector2(owner.transform.position.x, owner.transform.position.z);
                return Vector2.Distance(p, c) <= 1.65f;
            }
        }

        private void Awake()
        {
            _renderer = GetComponent<Renderer>();
            if (_renderer != null) _mat = _renderer.material;
            SetLitState(false);
        }

        public void SetLitState(bool unlocked)
        {
            if (_mat == null) return;
            Color c = unlocked ? new Color(0f, 1f, 0.4f, 1f) : new Color(0.9f, 0.15f, 0.25f, 1f);
            _mat.color = c;
            _mat.EnableKeyword("_EMISSION");
            _mat.SetColor("_EmissionColor", c * (unlocked ? 2.2f : 0.8f));
        }

        public void Interact(PlayerInteractor interactor)
        {
            if (!CanInteract) return;
            owner.TriggerAscend();
        }
    }
}
