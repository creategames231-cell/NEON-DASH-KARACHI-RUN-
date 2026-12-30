// Agent helper (play mode): one jump in slow motion from the side, with foot heights, and where the run cycle puts its feet.
using System.Threading.Tasks; using UnityEngine; using NeonDash;
public static class JumpLook
{
    static T F<T>() where T : Object => Object.FindAnyObjectByType<T>();
    static async Task W(float s) { float t = Time.time; while (Time.time - t < s) await Task.Yield(); }
    public static async Task<string> Go()
    {
        var m = F<RunnerMotor>(); F<ObstacleField>().Invulnerable = true; F<GameFlow>().Restart(); await W(2.6f);
        var h = F<HeroAnimator>(); var a = h.GetComponent<Animator>(); var chase = F<RunnerCamera>(); var cam = chase.GetComponent<Camera>(); chase.enabled = false; cam.fieldOfView = 40f;
        Transform B(HumanBodyBones b) => a.GetBoneTransform(b); var toe = new[] { B(HumanBodyBones.LeftToes), B(HumanBodyBones.RightToes) }; var hip = B(HumanBodyBones.Hips);
        void Place() { var p = m.transform.position; cam.transform.position = new Vector3(p.x + 5.2f, 1.7f, p.z + 0.6f); cam.transform.LookAt(new Vector3(p.x, 1.5f, p.z + 0.2f)); }
        string r = "run cycle: "; var last = -1f; Time.timeScale = 0.1f;
        for (float t0 = Time.time; Time.time - t0 < 0.75f;) { await Task.Yield(); Place(); if (Time.time - last < 0.04f) continue; last = Time.time; var s = a.GetCurrentAnimatorStateInfo(0); r += $"{s.normalizedTime % 1f:F2}/{s.length:F2}s L{toe[0].position.y:F2},{toe[0].position.z - hip.position.z:F2} R{toe[1].position.y:F2},{toe[1].position.z - hip.position.z:F2}; "; }
        F<RunnerInput>().Send(RunnerCommand.Jump); r += "\n jump: "; float start = Time.time; int k = 0;
        while (Time.time - start < 1.15f)
        {
            await Task.Yield(); Place(); if (Time.time - start < k * 0.05f) continue;
            r += $"{Time.time - start:F2} {m.Vertical.Phase} Y{m.Vertical.Y:F2} hip{hip.position.y:F2} L{toe[0].position.y:F2} R{toe[1].position.y:F2}; "; ScreenCapture.CaptureScreenshot($"Screenshots/j{k:00}.png"); k++;
        }
        Time.timeScale = 1f; chase.enabled = true; return r;
    }
    // Awkward cases: lowest and highest foot against the road, and which state he ends in.
    public static async Task<string> Edge()
    {
        var m = F<RunnerMotor>(); F<ObstacleField>().Invulnerable = true; F<GameFlow>().Restart(); await W(2.6f); var i = F<RunnerInput>(); var h = F<HeroAnimator>(); var a = h.GetComponent<Animator>();
        var toe = new[] { a.GetBoneTransform(HumanBodyBones.LeftToes), a.GetBoneTransform(HumanBodyBones.RightToes) }; string r = "";
        async Task Case(string name, params (float at, RunnerCommand c)[] cmds)
        {
            float t0 = Time.time, lowAt = 0f, low = 9f, top = 0f, step = 0f, prev = h.transform.position.y; int k = 0;
            while (Time.time - t0 < 2.2f)
            {
                if (k < cmds.Length && Time.time - t0 >= cmds[k].at) i.Send(cmds[k++].c); await Task.Yield();
                await Awaitable.EndOfFrameAsync(); float now = Mathf.Min(toe[0].position.y, toe[1].position.y); if (now < low) { low = now; lowAt = Time.time - t0; } top = Mathf.Max(top, m.Vertical.Y); step = Mathf.Max(step, Mathf.Abs(h.transform.position.y - prev) / Mathf.Max(Time.deltaTime, 1e-4f)); prev = h.transform.position.y;
            }
            var s = a.GetCurrentAnimatorStateInfo(0); r += $"{name}: lowest toe {low:F2} at {lowAt:F2} s, top {top:F2}, fastest rise {step:F0} m/s, ends in {(s.IsName("Run") ? "Run" : "NOT RUN")}, offset {h.transform.localPosition.y:F3}; ";
        }
        await Case("slide", (0f, RunnerCommand.Slide)); await Case("jump", (0f, RunnerCommand.Jump)); await Case("double", (0f, RunnerCommand.Jump), (0.62f, RunnerCommand.Jump)); await Case("jump then slide", (0f, RunnerCommand.Jump), (0.3f, RunnerCommand.Slide));
        await Case("slide then jump", (0f, RunnerCommand.Slide), (0.25f, RunnerCommand.Jump)); await Case("jump and lane", (0f, RunnerCommand.Jump), (0.1f, RunnerCommand.Left)); await Case("land then jump", (0f, RunnerCommand.Jump), (0.8f, RunnerCommand.Jump));
        return r;
    }
    // Running, then one slide, in slow motion from the side: pictures r00.. and s00.., with foot, hip and head heights.
    public static async Task<string> RunSlide()
    {
        var m = F<RunnerMotor>(); F<ObstacleField>().Invulnerable = true; F<GameFlow>().Restart(); await W(2.6f);
        var a = F<HeroAnimator>().GetComponent<Animator>(); var chase = F<RunnerCamera>(); var cam = chase.GetComponent<Camera>(); chase.enabled = false; cam.fieldOfView = 30f; Transform B(HumanBodyBones b) => a.GetBoneTransform(b);
        void Place() { var p = m.transform.position; cam.transform.position = new Vector3(p.x + 5.2f, 1.3f, p.z + 0.4f); cam.transform.LookAt(new Vector3(p.x, 0.95f, p.z)); }
        async Task<string> Film(string tag, float gap, int count)
        {
            string r = "\n" + tag + ": "; float t0 = Time.time;
            for (int k = 0; k < count;)
            {
                await Task.Yield(); Place(); if (Time.time - t0 < k * gap) continue; await Awaitable.EndOfFrameAsync();
                r += $"{Time.time - t0:F2} {m.Vertical.Phase} hip{B(HumanBodyBones.Hips).position.y:F2} head{B(HumanBodyBones.Head).position.y:F2} L{B(HumanBodyBones.LeftToes).position.y:F2} R{B(HumanBodyBones.RightToes).position.y:F2} hands{B(HumanBodyBones.LeftHand).position.y:F2},{B(HumanBodyBones.RightHand).position.y:F2}; "; ScreenCapture.CaptureScreenshot($"Screenshots/{tag}{k++:00}.png"); await Task.Yield();
            }
            return r;
        }
        Time.timeScale = 0.1f; string all = await Film("r", 0.045f, 12); F<RunnerInput>().Send(RunnerCommand.Slide); all += await Film("s", 0.05f, 24); Time.timeScale = 1f; chase.enabled = true; return all;
    }
    // One slide seen by the game's own camera and from the front.
    public static async Task<string> SlideBack()
    {
        var m = F<RunnerMotor>(); F<ObstacleField>().Invulnerable = true; F<GameFlow>().Restart(); await W(2.6f); var chase = F<RunnerCamera>(); var cam = chase.GetComponent<Camera>(); float fov = cam.fieldOfView;
        for (int view = 0; view < 2; view++)
        {
            Time.timeScale = 0.1f; F<RunnerInput>().Send(RunnerCommand.Slide); float t0 = Time.time;
            for (int k = 0; k < 6;) { await Task.Yield(); if (view == 1) { chase.enabled = false; cam.fieldOfView = 30f; var p = m.transform.position; cam.transform.position = p + new Vector3(-2.6f, 1.3f, 3.6f); cam.transform.LookAt(p + Vector3.up * 0.5f); } if (Time.time - t0 < 0.08f + k * 0.13f) continue; await Awaitable.EndOfFrameAsync(); ScreenCapture.CaptureScreenshot($"Screenshots/b{view * 6 + k++:00}.png"); await Task.Yield(); }
            Time.timeScale = 1f; await W(1f);
        }
        chase.enabled = true; cam.fieldOfView = fov; return "ok";
    }
}
