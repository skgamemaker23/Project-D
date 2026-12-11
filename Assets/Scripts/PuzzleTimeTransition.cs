using UnityEngine;
using PixeLadder.EasyTransition;

public class PuzzleTimeTransition : MonoBehaviour
{
    public TransitionEffect transition;
    public void PuzzleSceneGo(string _sceneName)
    {
        SceneTransitioner.Instance.LoadScene(_sceneName, transition);
    }
}
