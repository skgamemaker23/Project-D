using DialogueEditor;
using EasyPeasyFirstPersonController;
using PixeLadder.EasyTransition;
using UnityEngine;

public class PuzzleTime : MonoBehaviour
{
    //disable player movement when puzzle is active
    public GameObject Player;
    //transition effect for puzzle pop up/frame 
    public TransitionEffect transition;
    //tell player what to do with the puzzle 
    public NPCConversation howtopuzzle;
    //ENDING DIALOGUE 
    public NPCConversation endingdialogue;
    //puzzles 
    public GameObject wellpuzzle;
    public GameObject birdpuzzle;
    public GameObject rockpuzzle;
    //checks to see if the player has completed the puzzle
    public bool wellpuzzlecomplete;
    public bool birdpuzzlecomplete;
    public bool rockpuzzlecomplete;

    public int wellpiecesplaced = 0;
    public int birdpiecesplaced = 0;
    public int rockpiecesplaced = 0;

    public void TransitionPuzzles1()
    {
        //go to secret room 
        SceneTransitioner.Instance.PlayTransition(ActivateJigsaw1, transition);
        ConversationManager.Instance.StartConversation(howtopuzzle);
        //disable player movement when puzzle is active
        Player.GetComponent<CharacterController>().enabled = false;
        Player.GetComponent<FirstPersonController>().enabled = false;
        //unlock mouse for puzzle 
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

    }
    public void TransitionPuzzles2()
    {
        //go to secret room 
        SceneTransitioner.Instance.PlayTransition(ActivateJigsaw2, transition);
    }
    public void TransitionPuzzles3()
    {
        //go to secret room 
        SceneTransitioner.Instance.PlayTransition(ActivateJigsaw3, transition);
    }
    public void ActivateJigsaw1()
    {
        wellpuzzle.SetActive(true);
        birdpuzzle.SetActive(false);
        rockpuzzle.SetActive(false);
    }
    public void ActivateJigsaw2() 
    {
        birdpuzzle.SetActive(true);
        wellpuzzle.SetActive(false);
        rockpuzzle.SetActive(false);
    }
    public void ActivateJigsaw3()
    {
        rockpuzzle.SetActive(true);
        wellpuzzle.SetActive(false);
        birdpuzzle.SetActive(false);
    }

    public void WellPuzzlePiecePlaced()
    {
                wellpiecesplaced++;
    }
    public void BirdPuzzlePiecePlaced()
    {
                birdpiecesplaced++;
    }
    public void RockPuzzlePiecePlaced()
    {
                rockpiecesplaced++;
    }
    public void Update()
    {
        if(wellpiecesplaced == 12)
        {
            wellpuzzlecomplete = true;
            ActivateJigsaw2();
        }
        if(birdpiecesplaced == 12)
        {
            birdpuzzlecomplete = true;
            ActivateJigsaw3();
        }
        if(rockpiecesplaced == 12)
        {
            rockpuzzlecomplete = true;
            rockpuzzle.SetActive(false);
            ConversationManager.Instance.StartConversation(endingdialogue);
        }

    }


}
