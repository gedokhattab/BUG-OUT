using System;
using BugOut.Player;
using BugOut.UI;
using BugOut.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BugOut.Interaction
{
    public interface IInteractable
    {
        bool CanInteract { get; }
        void Interact(PlayerInteractor interactor);
    }

    /// <summary>
    /// Silent, zero-HUD interaction raycaster: left-clicking an interactable terminal or note activates it.
    /// </summary>
    public class PlayerInteractor : MonoBehaviour
    {
        public Camera playerCamera;
        public float interactDistance = 3.6f;
        public float aimAssistRadius = 0.14f;
        public LayerMask interactMask = ~0;

        public BugOutFirstPersonWalker Walker { get; private set; }
        public IInteractable CurrentTarget { get; private set; }

        private void Awake()
        {
            Walker = GetComponent<BugOutFirstPersonWalker>();
            if (playerCamera == null) playerCamera = GetComponentInChildren<Camera>();
        }

        private void Update()
        {
            bool blocked = (Walker != null && Walker.InputLocked)
                || ElevatorPortalController.IsAnyAscending
                || BugOutGuardAI.IsAnyGuardPursuing
                || BugOutCutscenePlayer.IsAnyPlaying
                || (BugOutMenuUI.Instance != null && BugOutMenuUI.Instance.IsOpen)
                || (StealthAlertHUD.Instance != null && (StealthAlertHUD.Instance.IsBustedOpen || StealthAlertHUD.Instance.IsEndingOpen));
            if (blocked)
            {
                CurrentTarget = null;
                return;
            }

            CurrentTarget = FindTarget();

            var mouse = Mouse.current;
            bool cursorLocked = Cursor.lockState == CursorLockMode.Locked;
            bool justRelocked = Walker != null && Walker.LastRelockFrame == Time.frameCount;
            if (cursorLocked && !justRelocked && mouse != null && CurrentTarget != null && mouse.leftButton.wasPressedThisFrame)
            {
                CurrentTarget.Interact(this);
            }
        }

        private IInteractable FindTarget()
        {
            if (playerCamera == null) return null;
            Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);

            return PickClosest(Physics.RaycastAll(ray, interactDistance, interactMask, QueryTriggerInteraction.Collide))
                ?? PickClosest(Physics.SphereCastAll(ray, aimAssistRadius, interactDistance, interactMask, QueryTriggerInteraction.Collide));
        }

        private IInteractable PickClosest(RaycastHit[] hits)
        {
            if (hits == null || hits.Length == 0) return null;
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            foreach (var hit in hits)
            {
                if (hit.collider == null || hit.collider.transform.IsChildOf(transform) || hit.collider.transform == transform)
                    continue;

                var target = hit.collider.GetComponentInParent<IInteractable>();
                if (target != null && target.CanInteract) return target;
            }
            return null;
        }
    }
}
