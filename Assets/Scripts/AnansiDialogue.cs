using DialogueEditor;
using UnityEngine;

public class AnansiDialogue : MonoBehaviour
{
    public NPCConversation conversation1;
    public NPCConversation conversation2;
    public void CheckPages(){
        if (inventory.page1Collected && inventory.page2Collected && inventory.page3Collected)
        {
            ConversationManager.Instance.StartConversation(conversation1);
        }
        else
        {
            ConversationManager.Instance.StartConversation(conversation2);
        }
    }
}
