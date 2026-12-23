using System.Text.Json;
using IptvOs.StbEmulator.Core.Bridge;
using IptvOs.StbEmulator.Core.Input;

namespace IptvOs.StbEmulator.Core.Tests;

public class PageMessageTests
{
    [Fact]
    public void Parses_calls_with_arguments()
    {
        Assert.True(PageMessage.TryParse("""{"t":"call","m":"SetViewport","a":[480,270.6,"760",true]}""", out var m));

        Assert.Equal(PageMessageKind.Call, m.Kind);
        Assert.Equal("SetViewport", m.Name);
        Assert.Equal(480, m.IntArg(0));
        Assert.Equal(270, m.IntArg(1));
        Assert.Equal(760, m.IntArg(2));
        Assert.Equal(1, m.IntArg(3));
        Assert.Equal(7, m.IntArg(9, 7));
        Assert.Equal("480", m.StringArg(0));
    }

    [Theory]
    [InlineData("""{"t":"stub","ns":"gSTB","m":"SetCASType"}""", PageMessageKind.Stub, "gSTB.SetCASType")]
    [InlineData("""{"t":"ready","url":"https://p.example/c/","title":"Portal"}""", PageMessageKind.Ready, "Portal")]
    [InlineData("""{"t":"log","text":"hello"}""", PageMessageKind.Log, "")]
    [InlineData("""{"t":"error","where":"stbEvent.onEvent","message":"x is undefined"}""", PageMessageKind.Error, "stbEvent.onEvent")]
    public void Parses_other_kinds(string json, PageMessageKind kind, string name)
    {
        Assert.True(PageMessage.TryParse(json, out var m));
        Assert.Equal(kind, m.Kind);
        Assert.Equal(name, m.Name);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[1,2]")]
    [InlineData("""{"m":"Play"}""")]
    [InlineData("""{"t":"call"}""")]
    [InlineData("""{"t":"unknown"}""")]
    public void Rejects_garbage(string json)
    {
        Assert.False(PageMessage.TryParse(json, out _));
    }

    [Fact]
    public void Host_messages_are_json_the_shim_understands()
    {
        var key = JsonDocument.Parse(HostMessage.Key(RemoteKeys.For(RemoteButton.Info))).RootElement;
        Assert.Equal("key", key.GetProperty("t").GetString());
        Assert.Equal(89, key.GetProperty("keyCode").GetInt32());
        Assert.True(key.GetProperty("alt").GetBoolean());

        var ev = JsonDocument.Parse(HostMessage.Event(4)).RootElement;
        Assert.Equal(4, ev.GetProperty("code").GetInt32());
        Assert.Equal("{}", ev.GetProperty("info").GetString());

        var st = JsonDocument.Parse(HostMessage.State(new PlayerState { Playing = true, Position = 1.23456, Mute = true })).RootElement;
        Assert.Equal(1.235, st.GetProperty("position").GetDouble());
        Assert.Equal(1, st.GetProperty("mute").GetInt32());
    }
}
