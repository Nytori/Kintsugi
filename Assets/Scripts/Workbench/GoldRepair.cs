using System.Collections;
using System.Collections.Generic;
using UnityEngine;

internal sealed class GoldRepair
{
    private const float Completion = 0.96f;
    private readonly PieceInteractor interactor;
    private readonly Material gold;
    private readonly VaseJoints joints;
    private readonly Transform root;
    private readonly GoldBrushHud hud;
    private readonly List<GoldInlay> inlays = new();
    private readonly List<Renderer> hidden = new();
    private Camera camera;
    private Pose original;
    private bool focused;
    private GoldInlay inlay;

    public Bounds SolvedBounds => joints.SolvedBounds;

    public GoldRepair(Transform root, PieceInteractor interactor, Material gold)
    {
        this.root = root;
        this.interactor = interactor;
        this.gold = gold;
        joints = new VaseJoints(root);
        hud = new GoldBrushHud(root.parent);
    }

    public IEnumerator Repair(Piece piece)
    {
        var edges = joints.Take(piece);
        if (edges.Count == 0 || !interactor.isActiveAndEnabled)
        {
            Debug.LogWarning($"No traceable joint or active workbench input for {piece.name}.", piece);
            yield break;
        }

        camera = interactor.ViewCamera;
        original = new Pose(camera.transform.position, camera.transform.rotation);
        focused = true;
        inlay = new GoldInlay(piece, edges, joints.Height, gold);
        inlays.Add(inlay);

        // A loose fragment can be between the lens and the assembled vase.
        foreach (Piece loose in root.GetComponentsInChildren<Piece>())
        {
            if (loose.IsSnapped)
                continue;
            foreach (Renderer renderer in loose.GetComponentsInChildren<Renderer>())
            {
                if (renderer.forceRenderingOff)
                    continue;
                hidden.Add(renderer);
                renderer.forceRenderingOff = true;
            }
        }

        float painted = 0f;
        Vector3 lastTouch = inlay.Samples[0].point;
        while (painted < inlay.Length * Completion)
        {
            Pose target = FrameNextSide(out float sectionLength);
            if (sectionLength <= 0f)
                break;

            inlay.Apply();
            yield return MoveCamera(target, 0.6f);

            Vector2 previous = default;
            bool dragging = false;
            float sectionPainted = 0f;
            while (painted < inlay.Length * Completion)
            {
                WorkbenchInput input = interactor.Controls;
                Vector2 pointer = input.PointerPosition;
                bool pressed = input.SelectHeld && camera.pixelRect.Contains(pointer) && Time.timeScale > 0;
                float radius = Mathf.Max(10f, camera.pixelHeight * 0.032f);
                float nearest = radius * radius;
                float depth = 0f;
                bool onSeam = false, changed = false;
                Vector2 from = dragging && !input.SelectPressed ? previous : pointer;
                Vector2 stroke = pointer - from;

                foreach (var sample in inlay.Samples)
                {
                    if (!sample.visible)
                        continue;

                    // Project the same points that define the gold submesh. No collider, UV
                    // readback or independent cursor coordinate system is involved.
                    Vector3 projected = camera.WorldToScreenPoint(sample.point);
                    Vector2 screen = projected;
                    float distance = (screen - pointer).sqrMagnitude;
                    if (pressed && distance <= nearest)
                    {
                        nearest = distance;
                        lastTouch = sample.point;
                        depth = projected.z;
                    }
                    if (sample.painted)
                        continue;

                    onSeam |= distance <= radius * radius;
                    float t = Mathf.Clamp01(Vector2.Dot(screen - from, stroke) / Mathf.Max(0.001f, stroke.sqrMagnitude));
                    if (pressed && (screen - (from + stroke * t)).sqrMagnitude <= radius * radius)
                    {
                        sample.painted = true;
                        sectionPainted += sample.weight;
                        painted += sample.weight;
                        changed = true;
                    }
                }

                // Don't leave the player searching for a sliver hidden under an overlapping end.
                bool complete = sectionPainted >= sectionLength * Completion;
                if (complete)
                {
                    foreach (var sample in inlay.Samples)
                        if (sample.visible)
                            sample.painted = true;
                    painted += sectionLength - sectionPainted;
                }
                if (changed)
                    inlay.Apply();
                if (depth > 0f || dragging)
                {
                    // Match the falloff to the brush at the depth of the painted joint.
                    float height = 2f * depth * Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * 0.5f);
                    inlay.SetGlow(lastTouch, height * radius / camera.pixelHeight);
                }
                hud.Show(pointer, radius, onSeam, pressed);
                previous = pointer;
                dragging = pressed;
                yield return null;
                if (complete)
                    break;
            }
            inlay.SetGlow(default, 0f);
            hud.Hide();
        }

        // Fill tiny missed gaps at the ends instead of requiring pixel-perfect strokes.
        foreach (var sample in inlay.Samples)
            sample.painted = true;
        inlay.Apply();

        // One wave from the last stroke, shared by every repaired joint on this vase.
        float furthest = 0f;
        foreach (GoldInlay joint in inlays)
            foreach (var sample in joint.Samples)
                furthest = Mathf.Max(furthest, (sample.point - lastTouch).sqrMagnitude);
        float width = joints.Height * 0.065f;
        float reach = Mathf.Sqrt(furthest) + width;
        yield return MoveCamera(original, 0.65f, 0.35f, progress =>
        {
            foreach (GoldInlay joint in inlays)
                joint.SetGlow(lastTouch, width, reach * progress);
        });
        foreach (GoldInlay joint in inlays)
            joint.ClearGlow();
        Restore();
    }

    private Pose FrameNextSide(out float sectionLength)
    {
        // A single break can wrap almost all the way around the neck. Prefer the
        // angle exposing the longest unpainted section, then turn to the next.
        Vector3 best = Vector3.zero;
        float bestScore = -1;
        for (int i = 0; i < 24; i++)
        {
            Vector3 view = Quaternion.AngleAxis(i * 15f, root.up) * root.forward;
            float score = 0;
            foreach (var sample in inlay.Samples)
            {
                if (!sample.painted && FacesView(sample, view))
                    score += sample.weight * Vector3.Dot(view, sample.normal);
            }
            if (score > bestScore)
            {
                best = view;
                bestScore = score;
            }
        }

        Quaternion rotation = Quaternion.LookRotation(-best - root.up * 0.06f, root.up);
        Quaternion inverse = Quaternion.Inverse(rotation);
        Bounds bounds = default;
        sectionLength = 0f;
        foreach (var sample in inlay.Samples)
        {
            sample.visible = !sample.painted && FacesView(sample, best);
            if (!sample.visible)
                continue;
            Vector3 p = inverse * (sample.point - root.position);
            if (sectionLength == 0f)
                bounds = new Bounds(p, Vector3.zero);
            else
                bounds.Encapsulate(p);
            sectionLength += sample.weight;
        }

        float halfHeight = Mathf.Max(joints.Height * 0.14f, bounds.extents.y, bounds.extents.x / camera.aspect);
        float distance = halfHeight / (0.73f * Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * 0.5f));
        distance = Mathf.Max(distance, camera.nearClipPlane * 1.5f) + bounds.extents.z;
        return new Pose(root.position + rotation * (bounds.center - Vector3.forward * distance), rotation);
    }

    private bool FacesView(GoldInlay.Sample sample, Vector3 view)
    {
        Vector3 radial = Vector3.ProjectOnPlane(sample.point - joints.Center, root.up).normalized;
        return Vector3.Dot(radial, view) > 0.58f && Vector3.Dot(view, sample.normal) > 0.3f;
    }

    private IEnumerator MoveCamera(Pose target, float duration, float hold = 0f, System.Action<float> effect = null)
    {
        Transform lens = camera.transform;
        var start = new Pose(lens.position, lens.rotation);
        Vector3 center = joints.Center;
        // Interpolate around the vase so a turn to the far side cannot cut through it.
        Vector3 a = Quaternion.Inverse(start.rotation) * (start.position - center);
        Vector3 b = Quaternion.Inverse(target.rotation) * (target.position - center);
        for (float elapsed = 0; elapsed < duration + hold; elapsed += Time.deltaTime)
        {
            effect?.Invoke(elapsed / (duration + hold));
            float t = Mathf.SmoothStep(0f, 1f, (elapsed - hold) / duration);
            Quaternion rotation = Quaternion.Slerp(start.rotation, target.rotation, t);
            lens.SetPositionAndRotation(center + rotation * Vector3.Lerp(a, b, t), rotation);
            yield return null;
        }
        lens.SetPositionAndRotation(target.position, target.rotation);
    }

    private void Restore()
    {
        if (focused && camera != null)
            camera.transform.SetPositionAndRotation(original.position, original.rotation);
        focused = false;
        foreach (Renderer renderer in hidden)
            if (renderer != null)
                renderer.forceRenderingOff = false;
        hidden.Clear();
        inlay = null;
    }

    public void Dispose()
    {
        Restore();
        hud.Dispose();
        foreach (GoldInlay joint in inlays)
        {
            joint.ClearGlow();
            Object.Destroy(joint.Mesh);
        }
    }
}
