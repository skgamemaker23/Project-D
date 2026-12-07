using DialogueEditor;
using PixeLadder.EasyTransition;
using UnityEngine;

public class EnterPortal : MonoBehaviour
{
    public TransitionEffect transition;
    public NPCConversation conversation;

    public void SecretRoom()
    {
        //go to secret room 
        SceneTransitioner.Instance.PlayTransition(MovePlayerSecretRoom, transition);

    }
    public void MainRoom()
    {
        //go back to main room 
        SceneTransitioner.Instance.PlayTransition(MovePlayerMainRoom, transition);
    }
    public void MovePlayerSecretRoom()
    {
        //move player to secret room 
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        player.transform.position = new Vector3(-34, 0, 8); 
    }
    public void MovePlayerMainRoom()
    {
        //move player back to main room 
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        player.transform.position = new Vector3(-7, 0, 4);
    }
    public void SecretetRoom1st()
    {
        SceneTransitioner.Instance.PlayTransition(MovePlayerSecretRoom, transition);
        ConversationManager.Instance.StartConversation(conversation);
    }
}
