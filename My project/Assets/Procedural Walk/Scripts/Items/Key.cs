using UnityEngine;

public class Key : MonoBehaviour, IInteractable
{
    public void Interact()
    {
        GameManager.Instance.CanOpenDoor = true;
        Destroy(gameObject);
    }
}
