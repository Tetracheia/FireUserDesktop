using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Tmds.DBus.Protocol;
using UserIdentityDesktop.Core.Models;
namespace UserIdentityDesktop.Service.Media;

internal sealed partial class ScreenCastPortal
{
    private const string RemoteInterface="org.freedesktop.portal.RemoteDesktop";
    private bool remoteDesktop,monitorSource;
    private bool pointerUsesStreamPixels;
    private CaptureGeometry? captureGeometry;
    private sealed record CaptureGeometry(int Width, int Height, double PixelAspect);
    private readonly SemaphoreSlim inputGate=new(1,1);
    private readonly HashSet<int> heldKeys=[],heldButtons=[];
    private long nextGrant,activeGrant;
    private int inputFailed;
    internal event Action? InputFailed;
    internal bool HasInputFailure => Volatile.Read(ref inputFailed) != 0;
    public bool RemoteControlRequested=>remoteDesktop;
    public uint GrantedDevices {get;private set;}
    public int LogicalWidth {get;private set;}
    public int LogicalHeight {get;private set;}
    internal bool HasCaptureGeometry => Volatile.Read(ref captureGeometry) != null;
    internal void SetCaptureGeometry(int width, int height, double pixelAspect) =>
        Volatile.Write(ref captureGeometry, width > 0 && height > 0 && double.IsFinite(pixelAspect) && pixelAspect > 0
            ? new CaptureGeometry(width, height, pixelAspect) : null);
    internal bool TryMapFramePoint(double x, double y, out double screenX, out double screenY)
    {
        screenX = screenY = 0;
        return Volatile.Read(ref captureGeometry) is { } geometry &&
            RemoteControlPolicy.TryMapScreenPoint(x, y, geometry.Width * geometry.PixelAspect, geometry.Height, out screenX, out screenY);
    }
    public bool CanControl=>remoteDesktop&&!Closed&&!HasInputFailure&&monitorSource&&(GrantedDevices&3)==3&&LogicalWidth>0&&LogicalHeight>0;
    public long EnableInput(){if(!CanControl)throw new InvalidOperationException("The desktop did not approve keyboard and pointer input for this screen.");var epoch=Interlocked.Increment(ref nextGrant);Volatile.Write(ref activeGrant,epoch);return epoch;}
    public void DisableInput(){Volatile.Write(ref activeGrant,0);_ = ReleaseInputAsync();}
    public async Task<bool> ApplyInputAsync(RemoteInput input,long epoch)
    {
        await inputGate.WaitAsync();
        try
        {
            if(!CanControl||epoch==0||epoch!=Volatile.Read(ref activeGrant))return false;
            if(!double.IsFinite(input.X)||!double.IsFinite(input.Y)||input.X<0||input.X>1||input.Y<0||input.Y>1)return false;
            if(input.Kind==6)
            {
                if(input.Code!=0||input.Down||!double.IsFinite(input.DeltaX)||!double.IsFinite(input.DeltaY)||Math.Abs(input.DeltaX)>10||Math.Abs(input.DeltaY)>10)return false;
                await AxisAsync(-input.DeltaX*120,-input.DeltaY*120);return true;
            }
            if(input.Kind==3){await ReleaseHeldCoreAsync();return true;}
            if(input.Kind==0)
            {
                var geometry = Volatile.Read(ref captureGeometry);
                if (pointerUsesStreamPixels && geometry == null) return false;
                var width = pointerUsesStreamPixels ? geometry!.Width : LogicalWidth;
                var height = pointerUsesStreamPixels ? geometry!.Height : LogicalHeight;
                await PointerAsync(input.X * (width - 1), input.Y * (height - 1));
                return true;
            }
            var code=input.Kind==1?input.Code switch{1=>0x110,2=>0x111,3=>0x112,4=>0x113,5=>0x114,_=>-1}:input.Kind==2?EvdevKey(input.Code):-1;
            if(code<0)return false;
            var held=input.Kind==1?heldButtons:heldKeys;
            if(!input.Down&&!held.Contains(code))return true;
            if(input.Down)held.Add(code);
            await NotifyAsync(input.Kind==1?"NotifyPointerButton":"NotifyKeyboardKeycode",code,input.Down?1u:0u);
            if(input.Down)held.Add(code);else held.Remove(code);
            return true;
        }
        catch (Exception error) { FailInput(error); throw; }
        finally{inputGate.Release();}
    }
    public async Task ReleaseInputAsync()
    {
        await inputGate.WaitAsync();
        try{await ReleaseHeldCoreAsync();}
        catch (Exception error) { FailInput(error); heldKeys.Clear(); heldButtons.Clear(); }
        finally{inputGate.Release();}
    }
    private async Task ReleaseHeldCoreAsync()
    {
        await Task.WhenAll(heldKeys.Select(code => NotifyAsync("NotifyKeyboardKeycode", code, 0))
            .Concat(heldButtons.Select(code => NotifyAsync("NotifyPointerButton", code, 0))));
        heldKeys.Clear();heldButtons.Clear();
    }
    private void FailInput(Exception error)
    {
        // A rejected input method doesn't close the compositor's capture session.
        Volatile.Write(ref activeGrant, 0);
        if (Interlocked.Exchange(ref inputFailed, 1) != 0 || Closed) return;
        Console.Error.WriteLine($"Wayland remote input disabled: {error.GetType().Name}{(error is DBusErrorReplyException reply ? " (" + reply.ErrorName + ")" : "")}.");
        InputFailed?.Invoke();
    }
    private Task NotifyAsync(string method,int code,uint state)
    {
        if(session==null)throw new IOException("The remote desktop session ended.");
        using var writer=connection.GetMessageWriter();
        writer.WriteMethodCallHeader(destination:Service,path:Path,@interface:RemoteInterface,member:method,signature:"oa{sv}iu");
        writer.WriteObjectPath(session);writer.WriteDictionary(new Dictionary<string,VariantValue>());writer.WriteInt32(code);writer.WriteUInt32(state);
        return connection.CallMethodAsync(writer.CreateMessage()).WaitAsync(TimeSpan.FromSeconds(2));
    }
    private Task AxisAsync(double x,double y)
    {
        if(session==null)throw new IOException("The remote desktop session ended.");
        using var writer=connection.GetMessageWriter();
        writer.WriteMethodCallHeader(destination:Service,path:Path,@interface:RemoteInterface,member:"NotifyPointerAxis",signature:"oa{sv}dd");
        writer.WriteObjectPath(session);writer.WriteDictionary(new Dictionary<string,VariantValue>{{"finish",true}});writer.WriteDouble(x);writer.WriteDouble(y);
        return connection.CallMethodAsync(writer.CreateMessage()).WaitAsync(TimeSpan.FromSeconds(2));
    }
    private Task PointerAsync(double x,double y)
    {
        if(session==null)throw new IOException("The remote desktop session ended.");
        using var writer=connection.GetMessageWriter();
        writer.WriteMethodCallHeader(destination:Service,path:Path,@interface:RemoteInterface,member:"NotifyPointerMotionAbsolute",signature:"oa{sv}udd");
        writer.WriteObjectPath(session);writer.WriteDictionary(new Dictionary<string,VariantValue>());writer.WriteUInt32(Node);writer.WriteDouble(x);writer.WriteDouble(y);
        return connection.CallMethodAsync(writer.CreateMessage()).WaitAsync(TimeSpan.FromSeconds(2));
    }
    internal static int EvdevKey(int hid)
    {
        ReadOnlySpan<int> letters=[30,48,46,32,18,33,34,35,23,36,37,38,50,49,24,25,16,19,31,20,22,47,17,45,21,44];
        if(hid is >=4 and <=29)return letters[hid-4];
        if(hid is >=30 and <=39)return hid-28;
        if(hid is >=58 and <=67)return hid+1;
        if(hid is >=104 and <=115)return hid+79;
        ReadOnlySpan<int> keypad=[79,80,81,75,76,77,71,72,73];
        if(hid is >=89 and <=97)return keypad[hid-89];
        return hid switch{40=>28,41=>1,42=>14,43=>15,44=>57,45=>12,46=>13,47=>26,48=>27,49 or 50=>43,51=>39,52=>40,53=>41,54=>51,55=>52,56=>53,57=>58,68=>87,69=>88,70=>99,71=>70,72=>119,73=>110,74=>102,75=>104,76=>111,77=>107,78=>109,79=>106,80=>105,81=>108,82=>103,83=>69,84=>98,85=>55,86=>74,87=>78,88=>96,98=>82,99=>83,100=>86,101=>127,103=>117,224=>29,225=>42,226=>56,227=>125,228=>97,229=>54,230=>100,231=>126,_=>-1};
    }
}
