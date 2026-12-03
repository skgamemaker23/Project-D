using UnityEngine;


public class changerecord : MonoBehaviour
{
    public AudioSource music1;
    public AudioSource music2;

    public bool firstmusic = true;
    public void ChangeMusic()

    {
        if (firstmusic == true)
        {
            music1.Play();
            music2.Stop();
            firstmusic = false;
        }
        else
        {
            music1.Stop();
            music2.Play();
            firstmusic = true;
        }

    }
   

    // Update is called once per frame

}
