using DialogueEditor;
using EasyPeasyFirstPersonController;
using PixeLadder.EasyTransition;
using UnityEngine;

public class PuzzleTime : MonoBehaviour
{
    //disable player movement when puzzle is active
    //transition effect for puzzle pop up/frame 
    public TransitionEffect transition;
    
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

    public void Start()
    {
        wellpiecesplaced = 0;
        birdpiecesplaced = 0;
        rockpiecesplaced = 0;
        wellpuzzlecomplete = false;
        birdpuzzlecomplete = false;
        rockpuzzlecomplete = false;
        //unlock cursor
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
