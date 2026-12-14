using UnityEngine;

public class GameManager : BaseSingleton<GameManager>
{
   private bool _canOpenDoor;

    public bool CanOpenDoor { get => _canOpenDoor; set => _canOpenDoor = value; }
}
