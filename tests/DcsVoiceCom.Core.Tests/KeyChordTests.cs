using DcsVoiceCom.Input;

namespace DcsVoiceCom.Tests;

public class KeyChordTests
{
    [Fact]
    public void Left_and_right_modifiers_differ_by_extended_flag_or_code()
    {
        var chord = KeyChord.Parse("RCtrl+RShift+G");

        Assert.Equal(["RCtrl", "RShift", "G"], chord.Keys.Select(k => k.Name));
        Assert.Equal(new ScanKey("RCtrl", 0x1D, true, true), chord.Keys[0]);
        Assert.Equal(0x36, chord.Keys[1].ScanCode);
        Assert.Equal(0x22, chord.Keys[2].ScanCode);
        Assert.Equal(KeyChord.Parse("LCtrl+G").Keys[0].ScanCode, chord.Keys[0].ScanCode);
        Assert.False(KeyChord.Parse("LCtrl+G").Keys[0].Extended);
        Assert.Equal(2, chord.Modifiers.Count());
        Assert.Single(chord.MainKeys);
    }

    [Fact]
    public void Accepts_aliases_and_case() =>
        Assert.Equal("LAlt+F10", KeyChord.Parse("alt+f10").ToString());

    [Fact]
    public void Rejects_unknown_keys() => Assert.Throws<FormatException>(() => KeyChord.Parse("Ctrl+Hyper"));

    [Theory]
    [InlineData("right shift-home", "RShift+Home")]
    [InlineData("Right Shift + Home", "RShift+Home")]
    [InlineData("RShift - Home", "RShift+Home")]
    [InlineData("left ctrl page up", "LCtrl+PageUp")]
    [InlineData("LCtrl+-", "LCtrl+Minus")]
    [InlineData("LCtrl--", "LCtrl+Minus")]
    [InlineData("LCtrl -", "LCtrl+Minus")]
    [InlineData("-", "Minus")]
    [InlineData("Ctrl++", "LCtrl+NumPlus")]
    public void Accepts_dashes_spaces_and_long_names(string typed, string expected) =>
        Assert.Equal(expected, KeyChord.Parse(typed).ToString());

    [Theory]
    [InlineData("LCtrl-")]
    [InlineData("-Home")]
    [InlineData("right shift-hyper")]
    [InlineData("LCtrl+")]
    public void Rejects_half_typed_chords(string typed) => Assert.Throws<FormatException>(() => KeyChord.Parse(typed));

    [Fact]
    public void Every_name_parses_and_every_key_has_its_own_code()
    {
        var keys = KeyTable.Names.Select(n => KeyChord.Parse(n).Keys.Single()).Distinct().ToList();
        Assert.Equal(keys.Count, keys.Select(k => (k.ScanCode, k.Extended)).Distinct().Count());
        Assert.All(keys, k => Assert.Equal(k, KeyChord.Parse(k.Name).Keys.Single()));
    }

    [Fact]
    public void Us_character_is_what_the_key_types()
    {
        char? Us(string name) => KeyTable.UsCharacter(KeyChord.Parse(name).Keys[0]);
        Assert.Equal('Y', Us("Y"));
        Assert.Equal('-', Us("Minus"));
        Assert.Null(Us("Home"));
        Assert.Null(Us("Num7"));
        Assert.Null(Us("Oem102"));
    }
}
