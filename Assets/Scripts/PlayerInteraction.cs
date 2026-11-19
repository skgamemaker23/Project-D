using UnityEngine;

public class PlayerInteractions : MonoBehaviour
{
    public float playereach = 3f;
    Interactable currentInteractable;
    void Update()
    {
        CheckInteraction();
        if (Input.GetKeyDown(KeyCode.E) && currentInteractable != null)
        {
            currentInteractable.Interact();
        }
    }
    void CheckInteraction()
    {
        //checks if the target is in reach, then checks for key code and it is is interactable 
        RaycastHit hit;
        Ray ray = new Ray(Camera.main.transform.position, Camera.main.transform.forward);
        if (Physics.Raycast(ray, out hit, playereach))
        {
            if (hit.collider.tag == "Interactable")
            {
                Interactable newInteracable = hit.collider.GetComponent<Interactable>();
                //if there is a currentinteractable and its not the new interactable 
                if (currentInteractable && newInteracable != currentInteractable)
                {
                    currentInteractable.DisableOutline();
                }
                if (newInteracable.enabled)
                {
                    SetNewCurrentInteractable(newInteracable);

                }
                else //not enabled 
                {
                    DisableCurrentInteractable();
                }
            }
            else //not interactable 
            {
                DisableCurrentInteractable();
            }
        }
        else //nothing is in reach 
        {
            DisableCurrentInteractable();
        }
    }
    void SetNewCurrentInteractable(Interactable newInteracable)
    {
        currentInteractable = newInteracable;
        currentInteractable.EnableOutline();
        HUDController.instance.EnableInteractionText(currentInteractable.message);
    }
    void DisableCurrentInteractable()
    {
        HUDController.instance.DisableInteractionText();
        if (currentInteractable)
        {
            currentInteractable.DisableOutline();
            currentInteractable = null;
        }

    }
}

