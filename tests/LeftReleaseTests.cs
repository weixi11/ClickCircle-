using System;
using ClickCircle;
using PDFXEdit;

// 左键松开手势的回归：圈注时按住左键稍微拖动过，松开也必须放圈；取字的拖动仍是框选。
internal static class LeftReleaseTests
{
    private static int checkedCases;

    private static void Expect(bool condition, string description)
    {
        if (!condition)
            throw new Exception("Failed: " + description);
        ++checkedCases;
    }

    private static void ExpectAction(LeftReleaseAction expected, bool picking, bool dragged,
        bool releaseInsidePage, string description)
    {
        LeftReleaseAction actual = LeftReleaseRouting.For(picking, dragged, releaseInsidePage);
        Expect(actual == expected, description + ": expected " + expected + ", got " + actual);
    }

    [STAThread]
    public static int Main()
    {
        try
        {
            ExpectAction(LeftReleaseAction.Click, false, false, true,
                "圈注状态原地单击放圈");
            ExpectAction(LeftReleaseAction.Click, false, true, true,
                "圈注状态按住左键拖动过，松开照样放圈（本次修复）");
            ExpectAction(LeftReleaseAction.None, false, true, false,
                "圈注状态拖动后松开点不在页内不落圈");
            ExpectAction(LeftReleaseAction.None, false, false, false,
                "圈注状态原地单击在页外不落圈");

            ExpectAction(LeftReleaseAction.BoxSelect, true, true, true,
                "取字状态拖动是框选");
            ExpectAction(LeftReleaseAction.BoxSelect, true, true, false,
                "取字状态拖动松开在页外也按框选处理（沿用原逻辑）");
            ExpectAction(LeftReleaseAction.Click, true, false, true,
                "取字状态原地单击取文字");
            ExpectAction(LeftReleaseAction.None, true, false, false,
                "取字状态原地单击在页外不处理");

            Expect(LeftReleaseRouting.For(false, true, true) == LeftReleaseRouting.For(false, false, true),
                "圈注状态拖动与不拖动的结果一致");
            Expect(LeftReleaseRouting.For(true, true, true) != LeftReleaseRouting.For(false, true, true),
                "取字拖动与圈注拖动的动作必须不同");

            // 分割视图捕获丢失策略：按下后丢捕获不立刻取消，等 UP；超时才放弃。
            DateTime now = new DateTime(2026, 12, 7, 12, 0, 0, DateTimeKind.Utc);
            Expect(GestureCapturePolicy.MouseUpTimeoutMs == 800, "捕获丢失等待 UP 的超时为 800ms");
            Expect(!GestureCapturePolicy.ShouldAbort(false, now.AddMilliseconds(-5000), now),
                "没有按住左键时不因捕获丢失取消手势");
            Expect(!GestureCapturePolicy.ShouldAbort(true, DateTime.MinValue, now),
                "没有发生捕获丢失时不取消手势");
            Expect(!GestureCapturePolicy.ShouldAbort(true, now.AddMilliseconds(-100), now),
                "捕获丢失 100ms 内继续等 UP（分割视图单击）");
            Expect(!GestureCapturePolicy.ShouldAbort(true, now.AddMilliseconds(-790), now),
                "捕获丢失 790ms 仍在等待 UP");
            Expect(GestureCapturePolicy.ShouldAbort(true, now.AddMilliseconds(-801), now),
                "捕获丢失超过 800ms 没有 UP 才取消手势");
            Expect(GestureCapturePolicy.ShouldAbort(true, now.AddMilliseconds(-5000), now),
                "捕获丢失很久没有 UP 必须取消手势");

            // 分割视图：手势进行中其它窗格的事件必须忽略；计时基准取最后的同窗格事件。
            Expect(GestureCapturePolicy.ShouldIgnoreEvent(true, false),
                "手势进行中忽略其它页面视图的事件（分割视图另一窗格失焦/滚动）");
            Expect(!GestureCapturePolicy.ShouldIgnoreEvent(true, true),
                "手势进行中处理手势所在窗格自己的事件");
            Expect(!GestureCapturePolicy.ShouldIgnoreEvent(false, false),
                "没有进行手势时不拦截任何窗格事件");
            Expect(GestureCapturePolicy.TimeoutAnchor(now.AddMilliseconds(-500), DateTime.MinValue) == now.AddMilliseconds(-500),
                "没有后续事件时以捕获丢失时刻计时");
            Expect(GestureCapturePolicy.TimeoutAnchor(now.AddMilliseconds(-900), now.AddMilliseconds(-100)) == now.AddMilliseconds(-100),
                "慢速拖动期间有同窗格事件时以最后事件时刻计时（避免 800ms 误杀）");
            Expect(GestureCapturePolicy.IsMouseActivityCode(0x0200),
                "鼠标移动算手势活动，刷新超时计时");
            Expect(GestureCapturePolicy.IsMouseActivityCode(0x0202),
                "鼠标抬起算手势活动，刷新超时计时");
            Expect(GestureCapturePolicy.IsMouseActivityCode((int)UIX_EventCodes.e_MouseCaptureLost),
                "捕获丢失算鼠标活动，刷新超时计时");
            Expect(!GestureCapturePolicy.IsMouseActivityCode(0x1952),
                "UIX e_Notify 等普通通知不刷新超时计时（否则 UP 丢失永远不超时）");

            Console.WriteLine("LeftRelease: " + checkedCases + " cases passed.");
            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(exception);
            return 1;
        }
    }
}
