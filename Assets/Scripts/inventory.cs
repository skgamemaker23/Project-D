using System.Collections;
using EasyPeasyFirstPersonController;
using UnityEngine;


public class inventory : MonoBehaviour
{
    public GameObject inventoryUI;
    public GameObject player;
    private bool InventoryOpen = false;
    public GameObject page1; 
    public GameObject page2;
    public GameObject page3;

    public static bool page1Collected = false;
    public static bool page2Collected = false;
    public static bool page3Collected = false;

    public void ShowPage()
    {
        if (page1Collected)
        {
            page1.SetActive(true);
        }
       
        if(page2Collected){
            page2.SetActive(true);
        }
        if(page3Collected){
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

        
        controller.enabled = !InventoryOpen; // Disable player movement when inventory is open
        controller.enabled = InventoryOpen; // Enable player movement when inventory is closed
        
        easyController.enabled = !InventoryOpen; // Disable easy controller when inventory is open
        easyController.enabled = InventoryOpen; // Enable easy controller when inventory is closed  
        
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

}