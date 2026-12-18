using UnityEngine;

[DefaultExecutionOrder(-32000)]
public class StagesAfterAnimator : MonoBehaviour { public ViewmodelStages o; void LateUpdate() { if (o != null) o.Sample(2); } }
