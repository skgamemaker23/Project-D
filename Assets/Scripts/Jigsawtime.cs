using DialogueEditor;
using PixeLadder.EasyTransition;
using UnityEngine;
using System.Collections;
public class PuzzleTime : MonoBehaviour
{
    
    [Header("Transition Effect")]
    public TransitionEffect transition;

    [Header("Ending Dialogue")]
    public NPCConversation endingdialogue;

    //puzzles 
    [Header("Puzzles-small")]
    public GameObject wellpuzzle;
    public GameObject birdpuzzle;
    public GameObject rockpuzzle;
    [Header("Puzzle Pages")]
    public GameObject page1puzzle_well;
    public GameObject page2puzzle_bird;
    public GameObject page3puzzle_rock;

    [Header("Images Completed")]
    //completed images 
    public GameObject wellfinished;
    public GameObject birdfinished;
    public GameObject rockfinished;
    //Pages - complete
    public GameObject page1;
    public GameObject page2;
    public GameObject page3;

    [Header("Pages Incomplete")]
    public GameObject page1_nowell;
    public GameObject page2_nobird;
    public GameObject page3_norock;

    [Header("Puzzle Completion Status")]
    //checks to see if the player has completed the puzzle
    public bool wellpuzzlecomplete;
    public bool birdpuzzlecomplete;
    public bool rockpuzzlecomplete;
    public bool page1complete;
    public bool page2complete;
    public bool page3complete;

    [Header("Pieces Count")]
    public int wellpiecesplaced = 0;
    public int birdpiecesplaced = 0;
    public int rockpiecesplaced = 0;

    [Header("Puzzle Space")]
    //whitesquare/puzzle space 
    public GameObject puzzlespace;

    public void Start()
    {
        wellpiecesplaced = 0;
        birdpiecesplaced = 0;
        rockpiecesplaced = 0;
        wellpuzzlecomplete = false;
        birdpuzzlecomplete = false;
        rockpuzzlecomplete = false;
        page1complete = false;
        page2complete = false;
        page3complete = false;
        //unlock cursor
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    IEnumerator WaitForBirdPuzzle()
    {
        yield return new WaitForSecondsRealtime(1f);
        TransitionPuzzles2();
    }

    IEnumerator WaitForRockPuzzle()
    {
        yield return new WaitForSecondsRealtime(1f);
        TransitionPuzzles3();
    }
    
    IEnumerator WaitForPage1()
    {
        
        puzzlespace.SetActive(false);
        yield return new WaitForSecondsRealtime(1f);
        TransitionPage1();
    }
    IEnumerator WaitForPage2()
    {
        
        yield return new WaitForSecondsRealtime(1f);
        TransitionPage2();
    }
    IEnumerator WaitForPage3()
    {
        
        yield return new WaitForSecondsRealtime(1f);
        TransitionPage3();
    }
    IEnumerator WaitForEndingDialogue()
    {
       
        yield return new WaitForSecondsRealtime(1f);
        page3.SetActive(false);
        page3puzzle_rock.SetActive(false);
        page3_norock.SetActive(false);
        ConversationManager.Instance.StartConversation(endingdialogue);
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
    public void TransitionPage1()
    {
        SceneTransitioner.Instance.PlayTransition(ActivatePage1, transition);
    }
    public void TransitionPage2()
    {
        SceneTransitioner.Instance.PlayTransition(ActivatePage2, transition);
    }
    public void TransitionPage3()
    {
        SceneTransitioner.Instance.PlayTransition(ActivatePage3, transition);
    }
    public void ActivatePage1()
    {
        rockfinished.SetActive(false);
        page1_nowell.SetActive(true);
        page1puzzle_well.SetActive(true);

    }
    public void ActivatePage2()
    {
        page1.SetActive(false);
        page1_nowell.SetActive(false);
        page1puzzle_well.SetActive(false);
        page2_nobird.SetActive(true);
        page2puzzle_bird.SetActive(true);
    }
    public void ActivatePage3()
    {
        page2.SetActive(false);
        page2_nobird.SetActive(false);
        page2puzzle_bird.SetActive(false);
        page3_norock.SetActive(true);
        page3puzzle_rock.SetActive(true);
    }
    public void ActivateJigsaw2() 
    {
        birdpuzzle.SetActive(true);
        wellpuzzle.SetActive(false);
        rockpuzzle.SetActive(false);
        wellfinished.SetActive(false);
    }
    public void ActivateJigsaw3()
    {
        rockpuzzle.SetActive(true);
        wellpuzzle.SetActive(false);
        birdpuzzle.SetActive(false);
        birdfinished.SetActive(false);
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

    public void Page1Complete()
    {
        page1complete = true;
    }
    public void Page2Complete()
    {
        page2complete = true;
    }
    public void Page3Complete()
    {
        page3complete = true;
    }
    public void Update()
    {
        if (wellpiecesplaced == 12 && !wellpuzzlecomplete)
        {
            wellpuzzlecomplete = true;
            wellpuzzle.SetActive(false);
            wellfinished.SetActive(true);

            StartCoroutine(WaitForBirdPuzzle());
        }

        if (birdpiecesplaced == 12 && !birdpuzzlecomplete)
        {
            birdpuzzlecomplete = true;
            birdpuzzle.SetActive(false);
            birdfinished.SetActive(true);

            StartCoroutine(WaitForRockPuzzle());
        }

        if (rockpiecesplaced == 12 && !rockpuzzlecomplete)
        {
            rockpuzzlecomplete = true;
            rockfinished.SetActive(true);
            rockpuzzle.SetActive(false);
            StartCoroutine(WaitForPage1());
        }
        if (page1complete) 
        { 
            page1.SetActive(true);
            page1complete = false;
            StartCoroutine(WaitForPage2()); 
        }

        if (page2complete) 
        { 
            page2.SetActive(true);
            page2complete = false;
            StartCoroutine(WaitForPage3()); 
        }
        
        if (page3complete)
        {
            page3.SetActive(true);
            page3complete = false;
            StartCoroutine(WaitForEndingDialogue());
        }

    }


    public void EndGame()
    {

        Application.Quit();

    }
    public void MainMenu(string _sceneName)
    {
        SceneTransitioner.Instance.LoadScene(_sceneName, transition);
    }


}
