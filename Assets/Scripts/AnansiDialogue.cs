using DialogueEditor;
using UnityEngine;

public class AnansiDialogue : MonoBehaviour
{
    public GameObject anansimission;
    public GameObject anansiblank;
    //foundpages 
    public NPCConversation done;
    //Ask questions
    public NPCConversation NOTdone;
    public void CheckPages(){
        if (inventory.page1Collected && inventory.page2Collected && inventory.page3Collected)
        {
            ConversationManager.Instance.StartConversation(done);
            anansimission.SetActive(false);
            anansiblank.SetActive(true);

        }
        else
        {
            ConversationManager.Instance.StartConversation(NOTdone);
        }
    }
}
