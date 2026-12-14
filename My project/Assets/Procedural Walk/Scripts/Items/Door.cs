using System;
using UnityEngine;

public class Door : MonoBehaviour, IInteractable
{
    [Header("References")]
    [SerializeField] private Transform _doorHandle;

    [Header("Opening")]
    [SerializeField] private float _openDuration = 1f;

    public Transform DoorHandle { get => _doorHandle; set => _doorHandle = value; }

    public void Interact()
    {
       
    }

}

