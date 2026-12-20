#if UNITY_EDITOR && LAST_SOLDIER_RUSTORE && UNITY_ANDROID
using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Video;
using Object = UnityEngine.Object;

public static partial class HomesteadChecks
{
    public static void Playback() => Begin("playback");

    // Decode the completed MP4 separately. Frame numbers refer to the actual
    // tour, not to screenshots rendered before encoding.
    static IEnumerator MoviePlayback()
    {
        var dir = Path.Combine(Root, "decoded");
        Directory.CreateDirectory(dir);
        var cameraTarget = new RenderTexture(1280, 720, 0);
        cameraTarget.Create();
        var player = new GameObject("Offline playback").AddComponent<VideoPlayer>();
        player.playOnAwake = false;
        player.audioOutputMode = VideoAudioOutputMode.None;
        player.renderMode = VideoRenderMode.RenderTexture;
        player.targetTexture = cameraTarget;
        player.source = VideoSource.Url;
        player.url = new Uri(Path.Combine(Root, "camp-cycle.mp4")).AbsoluteUri;
        string error = null;
        player.errorReceived += (sender, description) => error = description;
        player.Prepare();
        double limit = UnityEditor.EditorApplication.timeSinceStartup + 20;
        while (!player.isPrepared && error == null && UnityEditor.EditorApplication.timeSinceStartup < limit)
            yield return 1;
        Expect(player.isPrepared && error == null, "Decoder initialized " + error);
        Expect(player.width == 1280 && player.height == 720 && Math.Abs(player.frameRate - Fps) < .1 &&
            player.frameCount > 1000 && player.audioTrackCount == 1,
            player.width + "x" + player.height + " " + player.frameRate + " fps " + player.frameCount +
            " frames, " + player.audioTrackCount + " audio track(s)");
        player.Play();
        yield return 5;
        player.Pause();
        bool sought = false;
        player.seekCompleted += sender => sought = true;
        var texture = new Texture2D(cameraTarget.width, cameraTarget.height, TextureFormat.RGB24, false);
        foreach (int index in new[] { 15, 65, 120, 230, 311, 409, 501, 556, 680, 784, 880, 950, 1110 })
        {
            sought = false;
            player.frame = index;
            limit = UnityEditor.EditorApplication.timeSinceStartup + 8;
            while (!sought && error == null && UnityEditor.EditorApplication.timeSinceStartup < limit)
                yield return 1;
            yield return 3;
            Expect(sought && error == null && Math.Abs(player.frame - index) < 3, "Seek " + index + " actual " + player.frame + " " + error);
            var prev = RenderTexture.active;
            RenderTexture.active = cameraTarget;
            texture.ReadPixels(new Rect(0, 0, cameraTarget.width, cameraTarget.height), 0, 0);
            texture.Apply();
            RenderTexture.active = prev;
            float low = 1, high = 0;
            for (int y = 8; y < texture.height; y += 22)
            for (int x = 8; x < texture.width; x += 24)
            {
                float light = texture.GetPixel(x, y).grayscale;
                low = Mathf.Min(low, light);
                high = Mathf.Max(high, light);
            }
            Expect(high - low > .2f, "Visible range " + (high - low));
            File.WriteAllBytes(Path.Combine(dir, "frame-" + index + ".png"), texture.EncodeToPNG());
        }
        player.Stop();
        Object.Destroy(player.gameObject);
        Object.Destroy(texture);
        cameraTarget.Release();
        Object.Destroy(cameraTarget);
    }
}
#endif
