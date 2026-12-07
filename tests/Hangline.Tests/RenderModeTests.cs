using System.Windows.Interop;
using System.Windows.Media;

namespace Hangline.Tests;

[CollectionDefinition("Process render mode", DisableParallelization = true)]
public sealed class ProcessRenderModeCollection { }

[Collection("Process render mode")]
public class RenderModeTests
{
    [Fact]
    public void Software_rendering_is_opt_in()
    {
        RenderMode saved = RenderOptions.ProcessRenderMode;
        try
        {
            RenderOptions.ProcessRenderMode = RenderMode.Default;
            App.ApplyRenderMode(["--preview"]);
            Assert.Equal(RenderMode.Default, RenderOptions.ProcessRenderMode);

            App.ApplyRenderMode(["--preview", "--low-memory"]);
            Assert.Equal(RenderMode.SoftwareOnly, RenderOptions.ProcessRenderMode);
        }
        finally
        {
            RenderOptions.ProcessRenderMode = saved;
        }
    }
}
