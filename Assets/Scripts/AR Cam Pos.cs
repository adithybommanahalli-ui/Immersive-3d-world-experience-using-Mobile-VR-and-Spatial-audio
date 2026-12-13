using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class ARCamPos : MonoBehaviour
{
    public GameObject Player;

    void Update()
    {
        Player.transform.rotation = transform.rotation;
        Player.transform.position = transform.position;
    }
}