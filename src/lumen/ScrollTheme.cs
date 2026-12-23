// A LUMEN görgetősáv-stílusa (forrás: GlassUiPanel.cs).
using System;
using System.Windows;
using System.Windows.Markup;

namespace GlassControlWpf
{
    // iOS-szerű, vékony, áttetsző görgetősáv az egész alkalmazásban (nyilak és szürke sáv nélkül)
    public static class ScrollTheme
    {
        const string Xaml = @"<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
  <Style x:Key='SBThumb' TargetType='Thumb'>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='Thumb'>
          <Border x:Name='B' CornerRadius='4' Background='#59FFFFFF' Margin='3'/>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='B' Property='Background' Value='#9935E06F'/></Trigger>
            <Trigger Property='IsDragging' Value='True'><Setter TargetName='B' Property='Background' Value='#CC35E06F'/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>
  <Style x:Key='SBPage' TargetType='RepeatButton'>
    <Setter Property='Focusable' Value='False'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='RepeatButton'><Border Background='Transparent'/></ControlTemplate></Setter.Value></Setter>
  </Style>
  <ControlTemplate x:Key='SBV' TargetType='ScrollBar'>
    <Grid Background='Transparent'>
      <Track x:Name='PART_Track' IsDirectionReversed='True'>
        <Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand' Style='{StaticResource SBPage}'/></Track.DecreaseRepeatButton>
        <Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand' Style='{StaticResource SBPage}'/></Track.IncreaseRepeatButton>
        <Track.Thumb><Thumb Style='{StaticResource SBThumb}'/></Track.Thumb>
      </Track>
    </Grid>
  </ControlTemplate>
  <ControlTemplate x:Key='SBH' TargetType='ScrollBar'>
    <Grid Background='Transparent'>
      <Track x:Name='PART_Track'>
        <Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageLeftCommand' Style='{StaticResource SBPage}'/></Track.DecreaseRepeatButton>
        <Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageRightCommand' Style='{StaticResource SBPage}'/></Track.IncreaseRepeatButton>
        <Track.Thumb><Thumb Style='{StaticResource SBThumb}'/></Track.Thumb>
      </Track>
    </Grid>
  </ControlTemplate>
  <Style TargetType='ScrollBar'>
    <Setter Property='Background' Value='Transparent'/>
    <Setter Property='Width' Value='13'/>
    <Setter Property='MinWidth' Value='13'/>
    <Setter Property='Template' Value='{StaticResource SBV}'/>
    <Style.Triggers>
      <Trigger Property='Orientation' Value='Horizontal'>
        <Setter Property='Width' Value='Auto'/>
        <Setter Property='MinWidth' Value='0'/>
        <Setter Property='Height' Value='13'/>
        <Setter Property='Template' Value='{StaticResource SBH}'/>
      </Trigger>
    </Style.Triggers>
  </Style>
</ResourceDictionary>";
        public static void Apply(FrameworkElement fe)
        {
            try { ResourceDictionary rd = (ResourceDictionary)XamlReader.Parse(Xaml); fe.Resources.MergedDictionaries.Add(rd); } catch { }
        }
    }
}
