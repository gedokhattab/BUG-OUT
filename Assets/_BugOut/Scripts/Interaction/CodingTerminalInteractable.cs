using BugOut.Core;
using BugOut.UI;
using UnityEngine;

namespace BugOut.Interaction
{
    public class CodingTerminalInteractable : MonoBehaviour, IInteractable
    {
        public BugOutTaskId taskId = BugOutTaskId.Level1_BadgeChecksum;
        public bool overrideDamonTheme;
        public Transform customCameraPoint;

        public bool CanInteract => !GameStateManager.EnsureInstance().IsTaskSolved(taskId);

        public void Interact(PlayerInteractor interactor)
        {
            var spec = BugOutTaskCatalog.Get(taskId);
            GameStateManager.EnsureInstance().damonActive = overrideDamonTheme || spec.IsDamonVoice;

            Vector3 focusPos;
            Quaternion focusRot;
            if (customCameraPoint != null)
            {
                focusPos = customCameraPoint.position;
                focusRot = customCameraPoint.rotation;
            }
            else
            {
                Transform screen = FindChild(transform, "Screen_Display");
                Vector3 anchor = screen != null ? screen.position : transform.position + Vector3.up * 1.15f;
                Vector3 toPlayer = interactor.playerCamera.transform.position - anchor;
                toPlayer.y = 0f;
                toPlayer = toPlayer.sqrMagnitude < 0.01f ? -transform.forward : toPlayer.normalized;

                float dist = screen != null ? 0.95f : 1.15f;
                focusPos = anchor + toPlayer * dist + Vector3.up * 0.1f;
                focusRot = Quaternion.LookRotation((anchor - focusPos).normalized, Vector3.up);
            }

            TerminalUIController.EnsureInstance().OpenTerminal(this, interactor.Walker, focusPos, focusRot);
            if (taskId == BugOutTaskId.Level3B_FinalChoice)
                BugOutAudioManager.EnsureInstance().PlayFinalRackIntro();
        }

        private static Transform FindChild(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }
    }
}
