using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Hangline.Line;

namespace Hangline.Tests;

public class LineReorderTests
{
    [Fact]
    public async Task Dragged_card_follows_the_pointer_while_its_neighbour_slides_to_the_old_slot()
    {
        var finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var sta = new Thread(() =>
        {
            try
            {
                VerifyReorder();
                finished.SetResult();
            }
            catch (Exception ex) { finished.SetException(ex); }
        }) { IsBackground = true };
        sta.SetApartmentState(ApartmentState.STA);
        sta.Start();
        await finished.Task.WaitAsync(TimeSpan.FromSeconds(10));
    }

    private static void VerifyReorder()
    {
        string leftPath = Path.Combine(Path.GetTempPath(), $"hangline-{Guid.NewGuid():N}.png");
        string rightPath = Path.Combine(Path.GetTempPath(), $"hangline-{Guid.NewGuid():N}.png");
        try
        {
            var bitmap = BitmapSource.Create(1, 1, 96, 96, PixelFormats.Bgr24, null, new byte[3], 3);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (var file = File.Create(leftPath)) encoder.Save(file);
            File.Copy(leftPath, rightPath);

            var model = new LineModel();
            var motion = new MotionController();
            var surface = new LineSurface(model, motion);
            var left = Assert.IsType<Core.PeggedItem>(model.Hang(leftPath));
            var right = Assert.IsType<Core.PeggedItem>(model.Hang(rightPath));
            double leftX = CenterX(left.Id);
            double rightX = CenterX(right.Id);
            const double beyondSlot = 23;

            Assert.Equal(9, surface.BeginReorder(left.Id, leftX + 9), 6);
            surface.ReorderTo(left.Id, rightX + beyondSlot);
            Assert.Equal(new[] { right.Id, left.Id }, model.Items.Select(item => item.Id));
            Assert.Equal(rightX + beyondSlot, CenterX(left.Id), 6);
            Assert.Equal(rightX, CenterX(right.Id), 6);

            motion.Tick(1.0 / 60);
            surface.RelayoutVertical();
            Assert.InRange(CenterX(right.Id), leftX + 1, rightX - 1);

            surface.EndReorder(left.Id);
            Assert.Equal(rightX + beyondSlot, CenterX(left.Id), 6);
            for (int i = 0; i < 30; i++)
            {
                motion.Tick(1.0 / 60);
                surface.RelayoutVertical();
            }
            Assert.Equal(rightX, CenterX(left.Id), 6);
            Assert.Equal(leftX, CenterX(right.Id), 6);

            double CenterX(Guid id)
            {
                var rect = surface.CardRect(id)!.Value;
                return rect.X + rect.Width / 2;
            }
        }
        finally
        {
            File.Delete(leftPath);
            File.Delete(rightPath);
        }
    }
}
