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
        public string coworkerRecordName = "";

        public bool CanInteract => true;

        public void Interact(PlayerInteractor interactor)
        {
            var gs = GameStateManager.EnsureInstance();
            gs.UnlockExploit(unlocksExploitId);
            gs.ScanCoworkerDesk(coworkerRecordName);
            IntelOverlayUI.EnsureInstance().ShowCard(cardHeader, cardBody, isCrimsonTheme, interactor.Walker);
        }
    }
}
