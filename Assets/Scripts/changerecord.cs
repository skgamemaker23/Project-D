using UnityEngine;


public class changerecord : MonoBehaviour
{
    public AudioSource music1;
    public AudioSource music2;
    public AudioSource recordscatch;

    public bool firstmusic = true;
    public void ChangeMusic()

    {
        if (firstmusic == true)
        {
            recordscatch.Play();
            music1.Play();
            music2.Stop();
            firstmusic = false;
        }
        else
        {
            recordscatch.Play();
            music1.Stop();
            music2.Play();
            firstmusic = true;
        }

    }
   

    // Update is called once per frame

}
