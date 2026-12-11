using System.Collections;
using EasyPeasyFirstPersonController;
using UnityEngine;
using DialogueEditor;


public class inventory : MonoBehaviour
{
    //UI STUFF
    public GameObject inventoryUI;
    public GameObject player;
    private bool InventoryOpen = false;
    public GameObject page1;
    public GameObject page2;
    public GameObject page3;

    //DIALOGUE - Found Page 
    public NPCConversation foundapage;
    //DIALOGUE - All pages found 
    public NPCConversation allpagesfound;
    //PAGE COLLECTION
    public static bool page1Collected = false;
    public static bool page2Collected = false;
    public static bool page3Collected = false;
    public static bool pagesFound = false;

    public void Start()
    {
        inventoryUI.SetActive(false);
        page1.SetActive(false);
        page2.SetActive(false);
        page3.SetActive(false);
    }   
    public void ShowPage()
    {
        if (page1Collected)
        {
            page1.SetActive(true);
        }

        if (page2Collected)
        {
            page2.SetActive(true);
        }
        if (page3Collected)
        {
            page3.SetActive(true);
        }
    }
    void Update()
    {
        if (Input.GetKeyDown(KeyCode.I))
        {
            ToggleInventory();
        }
        ShowPage();


    }
    void ToggleInventory()
    {
        InventoryOpen = !InventoryOpen;
        inventoryUI.SetActive(InventoryOpen);

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        // Enable or disable player movement and first-person controller based on inventory state
        CharacterController controller = player.GetComponent<CharacterController>();
        FirstPersonController easyController = player.GetComponent<FirstPersonController>();

        if(InventoryOpen)
        {
            controller.enabled = false; // Disable player movement when inventory is open
            easyController.enabled = false; // Disable easy controller when inventory is open
        }
        else
        {
            controller.enabled = true; // Enable player movement when inventory is closed
            easyController.enabled = true; // Enable easy controller when inventory is closed
        }

        Time.timeScale = InventoryOpen ? 0f : 1f; // Pause the game when inventory is open

    }

    public void CollectPage(int pageNumber)
    {
        // Mark the corresponding page as collected based on the page number
        switch (pageNumber)
        {
            case 1:
                page1Collected = true;
                break;
            case 2:
                page2Collected = true;
                break;
            case 3:
                page3Collected = true;
                break;

        }

    }

    public void CheckPagesForDialogue()
    {
        if (page1Collected && page2Collected && page3Collected)
        {
            pagesFound = true;
            // Trigger the dialogue for all pages found
            ConversationManager.Instance.StartConversation(allpagesfound);
        }
        else
        {
            // Trigger the dialogue for found a page
            ConversationManager.Instance.StartConversation(foundapage);
        }





    }
}
