using PixeLadder.EasyTransition;
using UnityEngine;
using UnityEngine.SceneManagement;

public class mainmenu : MonoBehaviour
{
    public GameObject settings;
    public GameObject root;

    public GameObject tutorial;

    public GameObject credits;

    public AudioSource whoosh;

    public TransitionEffect transition;

    public void Play(string _sceneName)
    {
        whoosh.Play();
        SceneTransitioner.Instance.LoadScene(_sceneName, transition);
    }
    public void HowToPlay()
    {
        whoosh.Play();
        root.SetActive(false);
        tutorial.SetActive(true);
    }
    public void Settings()
    {
        whoosh.Play();
        root.SetActive(false);
        settings.SetActive(true);
    }
    public void Credits()
    {
        whoosh.Play();
        root.SetActive(false);
        credits.SetActive(true);
    }
    public void QuitButton()
    {
        whoosh.Play();
        Application.Quit();

    }
    public void BackButton()
    {
        whoosh.Play();
        root.SetActive(true);
        settings.SetActive(false);
        tutorial.SetActive(false);
        credits.SetActive(false);

    }


}