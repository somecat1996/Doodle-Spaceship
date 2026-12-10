using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>UFO：贴图不转向，而是随横向速度左右倾斜。自带的受击判定缩小在 RunLoadout（ufoHitboxScale）里。</summary>
public class UFO : PlayerController
{
    /// <summary>按横向速度左右倾斜（最多约 20°）。</summary>
    protected override void Turning()
    {
        playerSprite.transform.rotation = Quaternion.Euler(0, 0, -20 * currentSpeedVector.x);
    }
}
