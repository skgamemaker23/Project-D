using UnityEngine;
//code from tutorial GrassCat on yt 
public class unlockmouse : MonoBehaviour
{
    
    public void UnlockMouse()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }
}
