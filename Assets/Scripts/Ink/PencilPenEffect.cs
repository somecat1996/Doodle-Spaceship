using UnityEngine;

/// <summary>Pencil（默认笔）：墨线反弹敌方子弹，等于原来的行为。</summary>
public class PencilPenEffect : InkPenEffect
{
    public override void OnInkTrigger(Collider2D other)
    {
        stroke.TryReflect(other);
    }
}
