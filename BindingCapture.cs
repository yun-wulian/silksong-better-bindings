using InControl;
using UnityEngine;

namespace BetterBindings;

internal interface IBindingCaptureTarget
{
    void SetListening(bool listening);

    void SetBinding(BindingSpec spec);
}

internal static class BindingCapture
{
    private static IBindingCaptureTarget? target;

    private static PlayerAction? captureAction;

    private static BindingListenOptions? previousOptions;
    private static int cancelFrame = -1;
    private static int finishedFrame = -1;

    internal static bool IsListening => target != null;
    internal static bool SuppressShortcuts => IsListening || finishedFrame == Time.frameCount;

    internal static void Begin(IBindingCaptureTarget newTarget)
    {
        Cancel();

        InputHandler inputHandler = ManagerSingleton<InputHandler>.Instance;
        if (inputHandler == null || inputHandler.inputActions == null)
        {
            return;
        }

        UIButtonSkins? skins = UIManager.instance?.uiButtonSkins;
        if (skins?.listeningKey != null)
        {
            skins.listeningKey.StopActionListening();
            skins.listeningKey.AbortRebind();
        }

        target = newTarget;
        captureAction = inputHandler.inputActions.Jump;
        previousOptions = captureAction.ListenOptions;
        captureAction.ListenOptions = new BindingListenOptions
        {
            IncludeControllers = false,
            IncludeUnknownControllers = false,
            IncludeNonStandardControls = false,
            IncludeMouseButtons = true,
            IncludeMouseScrollWheel = true,
            IncludeKeys = true,
            IncludeModifiersAsFirstClassKeys = true,
            OnBindingFound = OnBindingFound,
        };

        target.SetListening(true);
        captureAction.ListenForBinding();
    }

    internal static void Cancel(IBindingCaptureTarget? expectedTarget = null)
    {
        if (expectedTarget != null && !ReferenceEquals(target, expectedTarget))
        {
            return;
        }

        Finish(null);
    }

    internal static bool HandleMenuCancel(IBindingCaptureTarget expectedTarget)
    {
        if (ReferenceEquals(target, expectedTarget))
        {
            CancelFromInput();
            return true;
        }
        // InControl can see Escape before Unity dispatches the same press to the menu.
        return cancelFrame == Time.frameCount;
    }

    private static void CancelFromInput()
    {
        cancelFrame = Time.frameCount;
        Finish(null);
    }

    private static bool OnBindingFound(PlayerAction action, BindingSource binding)
    {
        if (!BindingSpec.TryFromBinding(binding, out BindingSpec spec))
        {
            return false;
        }

        if (spec.Kind == BindingKind.Key && spec.Key == Key.Escape)
        {
            CancelFromInput();
            return false;
        }

        if (spec.Kind == BindingKind.Key && spec.Key == Key.Backspace)
        {
            Finish(BindingSpec.None);
            return false;
        }

        Finish(spec);
        return false;
    }

    private static void Finish(BindingSpec? result)
    {
        IBindingCaptureTarget? completedTarget = target;
        PlayerAction? completedAction = captureAction;
        BindingListenOptions? optionsToRestore = previousOptions;

        target = null;
        captureAction = null;
        previousOptions = null;

        if (completedAction != null)
        {
            completedAction.StopListeningForBinding();
            completedAction.ListenOptions = optionsToRestore;
        }

        if (completedTarget == null)
        {
            return;
        }
        finishedFrame = Time.frameCount;

        if (result.HasValue)
        {
            completedTarget.SetBinding(result.Value);
        }

        completedTarget.SetListening(false);
    }
}
