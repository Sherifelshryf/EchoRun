using UnityEngine;
using UnityEngine.UI;

namespace EchoRun
{
    /// <summary>
    /// An invisible raycast target that draws nothing. A child of a small button, it enlarges the button's touch area
    /// (taps bubble up to the parent's Button) without overdraw, so a compact icon still gets a 48 dp hit target.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class TouchArea : Graphic
    {
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
        }
    }
}
