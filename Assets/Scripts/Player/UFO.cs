using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class UFO : PlayerController
{
    protected override void Turning()
    {
        playerSprite.transform.rotation = Quaternion.Euler(0, 0, -20 * currentSpeedVector.x);
    }
}
