using DialogueEditor;
using PixeLadder.EasyTransition;
using UnityEngine;


public class EnterPortal : MonoBehaviour
{
    public TransitionEffect transition;
    public NPCConversation secretroomopening;
    public AudioSource music1;
    public AudioSource music2;
    public AudioSource secret;

    public bool firsttime = true;


    public void SecretRoom()
    {
        //go to secret room 
        if (firsttime)
        {
            ConversationManager.Instance.StartConversation(secretroomopening);
            firsttime = false;
        }
        SceneTransitioner.Instance.PlayTransition(MovePlayerSecretRoom, transition);
        music1.volume = 0.0f;
        music2.volume = 0.0f;
        secret.volume = 1.0f;

    }
    public void MainRoom()
    {
        //go back to main room 
        SceneTransitioner.Instance.PlayTransition(MovePlayerMainRoom, transition);
        music1.volume = 1.0f;
        music2.volume = 1.0f;
        secret.volume = 0.0f;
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
    
}
