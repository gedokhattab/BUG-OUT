using BugOut.Core;
using BugOut.UI;
using UnityEngine;

namespace BugOut.Interaction
{
    public class IntelPickup : MonoBehaviour, IInteractable
    {
        public string cardHeader = "VANCE SYSTEMS // INTEL";
        [TextArea(4, 10)] public string cardBody = "";
        public bool isCrimsonTheme;
        public string unlocksExploitId = "";

        private bool IsRemovableProp => !gameObject.name.Contains("Monitor") && !gameObject.name.Contains("Whiteboard");
        public bool CanInteract => gameObject.activeSelf;

        private void Start()
        {
            if (IsRemovableProp && GameManager.Instance != null && GameManager.Instance.HasIntel(cardHeader))
                gameObject.SetActive(false);
        }

        public void Interact(PlayerInteract interactor)
        {
            var gs = GameManager.EnsureInstance();
            gs.UnlockExploit(unlocksExploitId);
            gs.CollectIntel(cardHeader, cardBody);
            string extra = !string.IsNullOrEmpty(unlocksExploitId) ? "  [EXPLOIT UNLOCKED]" : "";
            AlertHUD.EnsureInstance().ShowStatusBanner("INTEL COLLECTED" + extra, $"{cardHeader} — open any Terminal -> INTEL / BADGES tab to read.", 2.8f);
            if (IsRemovableProp) gameObject.SetActive(false);
        }
    }
}
