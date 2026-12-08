using UnityEngine;

public class DisableChildren : MonoBehaviour
{
    public GameObject parentObject; // The parent GameObject to process

   

    public void DisableAllChildren(GameObject parent)
    {
        foreach (Transform child in parent.transform)
        {
            if (child.gameObject != null)
            {
                child.gameObject.SetActive(false); // Deactivate child
            }
        }
    }
}
