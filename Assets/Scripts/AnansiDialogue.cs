using DialogueEditor;
using UnityEngine;

public class AnansiDialogue : MonoBehaviour
{
    //foundpages 
    public NPCConversation done;
    //Ask questions
    public NPCConversation NOTdone;
    public void CheckPages(){
        if (inventory.page1Collected && inventory.page2Collected && inventory.page3Collected)
        {
            ConversationManager.Instance.StartConversation(done);
        }
        else
        {
            ConversationManager.Instance.StartConversation(NOTdone);
        }
    }
}
