
using UnityEngine;

public class OpenPortal : MonoBehaviour
{
    public float speed = 2f;
    public bool open = false;

    private float timer = 0f;
    private float openDuration = 6f;

    private Vector3 targetPosition;

    public AudioSource portalSound;


    private void Start()
    {
        targetPosition = transform.position + new Vector3(0f, 0f, 2f);
    }

    public void Open()
    {
        open = true;
        timer = 0f;
    }

    private void Update()
    {
        if (open)
        {
            portalSound.Play();
            timer += Time.deltaTime;

            transform.position = Vector3.MoveTowards(
                transform.position,
                targetPosition,
                speed * Time.deltaTime
            );

            if (timer >= openDuration ||
                transform.position == targetPosition)
            {
                open = false;
                
            }
        }
    }
}
