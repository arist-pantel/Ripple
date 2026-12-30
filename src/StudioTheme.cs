using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Markup;

namespace Ripple
{
    // One scoped resource dictionary keeps the Studio consistent without changing the widget.
    // The app is built directly with csc, so these WPF templates are loaded from XAML at runtime.
    internal static class StudioTheme
    {
        internal static void Apply(Window window)
        {
            window.Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Parse(Templates));
            window.SourceInitialized += (sender, e) =>
            {
                // Keep native resizing and system controls, but request a matching dark title bar.
                try
                {
                    int enabled = 1;
                    IntPtr handle = new WindowInteropHelper(window).Handle;
                    if (DwmSetWindowAttribute(handle, 20, ref enabled, sizeof(int)) != 0)
                        DwmSetWindowAttribute(handle, 19, ref enabled, sizeof(int));
                }
                catch (DllNotFoundException) { }
                catch (EntryPointNotFoundException) { }
            };
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        private const string Templates = @"<ResourceDictionary xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation""
 xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"">
    <SolidColorBrush x:Key=""Surface"" Color=""#151D29""/>
    <SolidColorBrush x:Key=""Raised"" Color=""#202D3B""/>
    <SolidColorBrush x:Key=""Edge"" Color=""#354454""/>
    <SolidColorBrush x:Key=""Ink"" Color=""#EFF5FA""/>
    <SolidColorBrush x:Key=""Muted"" Color=""#9FB3C5""/>
    <SolidColorBrush x:Key=""Accent"" Color=""#77DCEB""/>

    <Style TargetType=""{x:Type Button}"">
        <Setter Property=""Background"" Value=""{StaticResource Surface}""/>
        <Setter Property=""Foreground"" Value=""{StaticResource Ink}""/>
        <Setter Property=""BorderBrush"" Value=""{StaticResource Edge}""/>
        <Setter Property=""BorderThickness"" Value=""1""/>
        <Setter Property=""Padding"" Value=""12,7""/>
        <Setter Property=""HorizontalContentAlignment"" Value=""Center""/>
        <Setter Property=""VerticalContentAlignment"" Value=""Center""/>
        <Setter Property=""FocusVisualStyle"" Value=""{x:Null}""/>
        <Setter Property=""Template"">
            <Setter.Value>
                <ControlTemplate TargetType=""{x:Type Button}"">
                    <Grid x:Name=""Root"">
                        <Border x:Name=""Frame"" Background=""{TemplateBinding Background}"" BorderBrush=""{TemplateBinding BorderBrush}""
                                BorderThickness=""{TemplateBinding BorderThickness}"" CornerRadius=""8""/>
                        <Border x:Name=""Hover"" CornerRadius=""8"" Background=""#00FFFFFF"" IsHitTestVisible=""False""/>
                        <ContentPresenter Margin=""{TemplateBinding Padding}"" HorizontalAlignment=""{TemplateBinding HorizontalContentAlignment}""
                                          VerticalAlignment=""{TemplateBinding VerticalContentAlignment}"" RecognizesAccessKey=""True""/>
                    </Grid>
                    <ControlTemplate.Triggers>
                        <Trigger Property=""IsMouseOver"" Value=""True"">
                            <Setter TargetName=""Frame"" Property=""BorderBrush"" Value=""{StaticResource Accent}""/>
                            <Setter TargetName=""Hover"" Property=""Background"" Value=""#12FFFFFF""/>
                        </Trigger>
                        <Trigger Property=""IsKeyboardFocused"" Value=""True"">
                            <Setter TargetName=""Frame"" Property=""BorderBrush"" Value=""{StaticResource Accent}""/>
                        </Trigger>
                        <Trigger Property=""IsPressed"" Value=""True"">
                            <Setter TargetName=""Hover"" Property=""Background"" Value=""#24FFFFFF""/>
                        </Trigger>
                        <Trigger Property=""IsEnabled"" Value=""False"">
                            <Setter TargetName=""Root"" Property=""Opacity"" Value="".30""/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <Style TargetType=""{x:Type CheckBox}"">
        <Setter Property=""Foreground"" Value=""{StaticResource Ink}""/>
        <Setter Property=""FocusVisualStyle"" Value=""{x:Null}""/>
        <Setter Property=""VerticalContentAlignment"" Value=""Center""/>
        <Setter Property=""Template"">
            <Setter.Value>
                <ControlTemplate TargetType=""{x:Type CheckBox}"">
                    <Grid x:Name=""Root"">
                        <Grid.ColumnDefinitions><ColumnDefinition Width=""Auto""/><ColumnDefinition Width=""*""/></Grid.ColumnDefinitions>
                        <Border x:Name=""ToggleTrack"" Width=""34"" Height=""19"" CornerRadius=""10"" Background=""#344454""
                                BorderBrush=""{StaticResource Edge}"" BorderThickness=""1"" VerticalAlignment=""Center"">
                            <Border x:Name=""Knob"" Width=""13"" Height=""13"" CornerRadius=""7"" Background=""#A6B6C5""
                                    HorizontalAlignment=""Left"" Margin=""2,0"" VerticalAlignment=""Center""/>
                        </Border>
                        <ContentPresenter Grid.Column=""1"" Margin=""7,0,0,0"" VerticalAlignment=""{TemplateBinding VerticalContentAlignment}""
                                          RecognizesAccessKey=""True""/>
                    </Grid>
                    <ControlTemplate.Triggers>
                        <Trigger Property=""IsChecked"" Value=""True"">
                            <Setter TargetName=""ToggleTrack"" Property=""Background"" Value=""{StaticResource Accent}""/>
                            <Setter TargetName=""ToggleTrack"" Property=""BorderBrush"" Value=""{StaticResource Accent}""/>
                            <Setter TargetName=""Knob"" Property=""HorizontalAlignment"" Value=""Right""/>
                            <Setter TargetName=""Knob"" Property=""Background"" Value=""#152633""/>
                        </Trigger>
                        <Trigger Property=""IsMouseOver"" Value=""True""><Setter TargetName=""ToggleTrack"" Property=""BorderBrush"" Value=""{StaticResource Ink}""/></Trigger>
                        <Trigger Property=""IsKeyboardFocused"" Value=""True""><Setter TargetName=""ToggleTrack"" Property=""BorderBrush"" Value=""{StaticResource Ink}""/></Trigger>
                        <Trigger Property=""IsEnabled"" Value=""False""><Setter TargetName=""Root"" Property=""Opacity"" Value="".35""/></Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <Style x:Key=""StudioScrollThumb"" TargetType=""{x:Type Thumb}"">
        <Setter Property=""OverridesDefaultStyle"" Value=""True""/>
        <Setter Property=""Template""><Setter.Value>
            <ControlTemplate TargetType=""{x:Type Thumb}"">
                <Border x:Name=""Grip"" Background=""#3C5265"" CornerRadius=""4"" Margin=""1""/>
                <ControlTemplate.Triggers>
                    <Trigger Property=""IsMouseOver"" Value=""True""><Setter TargetName=""Grip"" Property=""Background"" Value=""{StaticResource Accent}""/></Trigger>
                    <Trigger Property=""IsDragging"" Value=""True""><Setter TargetName=""Grip"" Property=""Background"" Value=""{StaticResource Accent}""/></Trigger>
                </ControlTemplate.Triggers>
            </ControlTemplate>
        </Setter.Value></Setter>
    </Style>
    <Style x:Key=""ClearPageButton"" TargetType=""{x:Type RepeatButton}"">
        <Setter Property=""Focusable"" Value=""False""/>
        <Setter Property=""Template""><Setter.Value><ControlTemplate TargetType=""{x:Type RepeatButton}""><Border Background=""Transparent""/></ControlTemplate></Setter.Value></Setter>
    </Style>
    <Style x:Key=""StudioScrollBar"" TargetType=""{x:Type ScrollBar}"">
        <Setter Property=""Width"" Value=""9""/>
        <Setter Property=""MinWidth"" Value=""0""/>
        <Setter Property=""MinHeight"" Value=""0""/>
        <Setter Property=""Background"" Value=""Transparent""/>
        <Setter Property=""Focusable"" Value=""False""/>
        <Setter Property=""Template""><Setter.Value>
            <ControlTemplate TargetType=""{x:Type ScrollBar}"">
                <Border Background=""#18222E"" CornerRadius=""4"">
                    <Track x:Name=""PART_Track"" IsDirectionReversed=""True"" Orientation=""{TemplateBinding Orientation}"">
                        <Track.DecreaseRepeatButton><RepeatButton x:Name=""Before"" Command=""{x:Static ScrollBar.PageUpCommand}"" Style=""{StaticResource ClearPageButton}""/></Track.DecreaseRepeatButton>
                        <Track.Thumb><Thumb Style=""{StaticResource StudioScrollThumb}"" MinHeight=""18""/></Track.Thumb>
                        <Track.IncreaseRepeatButton><RepeatButton x:Name=""After"" Command=""{x:Static ScrollBar.PageDownCommand}"" Style=""{StaticResource ClearPageButton}""/></Track.IncreaseRepeatButton>
                    </Track>
                </Border>
                <ControlTemplate.Triggers>
                    <Trigger Property=""Orientation"" Value=""Horizontal"">
                        <Setter TargetName=""PART_Track"" Property=""IsDirectionReversed"" Value=""False""/>
                        <Setter TargetName=""Before"" Property=""Command"" Value=""{x:Static ScrollBar.PageLeftCommand}""/>
                        <Setter TargetName=""After"" Property=""Command"" Value=""{x:Static ScrollBar.PageRightCommand}""/>
                    </Trigger>
                </ControlTemplate.Triggers>
            </ControlTemplate>
        </Setter.Value></Setter>
        <Style.Triggers><Trigger Property=""Orientation"" Value=""Horizontal""><Setter Property=""Width"" Value=""Auto""/><Setter Property=""Height"" Value=""9""/></Trigger></Style.Triggers>
    </Style>

    <Style x:Key=""StudioScroll"" TargetType=""{x:Type ScrollViewer}"">
        <Setter Property=""Template""><Setter.Value>
            <ControlTemplate TargetType=""{x:Type ScrollViewer}"">
                <Grid>
                    <Grid.RowDefinitions><RowDefinition Height=""*""/><RowDefinition Height=""Auto""/></Grid.RowDefinitions>
                    <Grid.ColumnDefinitions><ColumnDefinition Width=""*""/><ColumnDefinition Width=""Auto""/></Grid.ColumnDefinitions>
                    <ScrollContentPresenter x:Name=""PART_ScrollContentPresenter"" Content=""{TemplateBinding Content}""
                                            ContentTemplate=""{TemplateBinding ContentTemplate}"" CanContentScroll=""{TemplateBinding CanContentScroll}""/>
                    <ScrollBar x:Name=""PART_VerticalScrollBar"" Grid.Column=""1"" Margin=""6,0,0,0"" Orientation=""Vertical""
                               Style=""{StaticResource StudioScrollBar}"" Maximum=""{TemplateBinding ScrollableHeight}""
                               ViewportSize=""{TemplateBinding ViewportHeight}"" Visibility=""{TemplateBinding ComputedVerticalScrollBarVisibility}""
                               Value=""{Binding VerticalOffset, RelativeSource={RelativeSource TemplatedParent}, Mode=OneWay}""/>
                    <ScrollBar x:Name=""PART_HorizontalScrollBar"" Grid.Row=""1"" Margin=""0,6,0,0"" Orientation=""Horizontal""
                               Style=""{StaticResource StudioScrollBar}"" Maximum=""{TemplateBinding ScrollableWidth}""
                               ViewportSize=""{TemplateBinding ViewportWidth}"" Visibility=""{TemplateBinding ComputedHorizontalScrollBarVisibility}""
                               Value=""{Binding HorizontalOffset, RelativeSource={RelativeSource TemplatedParent}, Mode=OneWay}""/>
                </Grid>
            </ControlTemplate>
        </Setter.Value></Setter>
    </Style>

    <Style x:Key=""SliderFilledTrack"" TargetType=""{x:Type RepeatButton}"">
        <Setter Property=""Focusable"" Value=""False""/>
        <Setter Property=""Template""><Setter.Value><ControlTemplate TargetType=""{x:Type RepeatButton}"">
            <Grid Background=""Transparent""><Border Background=""{StaticResource Accent}"" Height=""4"" CornerRadius=""2"" VerticalAlignment=""Center""/></Grid>
        </ControlTemplate></Setter.Value></Setter>
    </Style>
    <Style x:Key=""SliderRestTrack"" TargetType=""{x:Type RepeatButton}"">
        <Setter Property=""Focusable"" Value=""False""/>
        <Setter Property=""Template""><Setter.Value><ControlTemplate TargetType=""{x:Type RepeatButton}"">
            <Grid Background=""Transparent""><Border Background=""#344454"" Height=""4"" CornerRadius=""2"" VerticalAlignment=""Center""/></Grid>
        </ControlTemplate></Setter.Value></Setter>
    </Style>
    <Style x:Key=""StudioSliderThumb"" TargetType=""{x:Type Thumb}"">
        <Setter Property=""Width"" Value=""16""/><Setter Property=""Height"" Value=""16""/>
        <Setter Property=""Template""><Setter.Value><ControlTemplate TargetType=""{x:Type Thumb}"">
            <Border x:Name=""Dot"" Background=""{StaticResource Accent}"" BorderBrush=""#B4F7FF"" BorderThickness=""1"" CornerRadius=""8""/>
            <ControlTemplate.Triggers>
                <Trigger Property=""IsMouseOver"" Value=""True""><Setter TargetName=""Dot"" Property=""Background"" Value=""#C5FCFF""/></Trigger>
                <Trigger Property=""IsDragging"" Value=""True""><Setter TargetName=""Dot"" Property=""Background"" Value=""White""/></Trigger>
            </ControlTemplate.Triggers>
        </ControlTemplate></Setter.Value></Setter>
    </Style>
    <Style TargetType=""{x:Type Slider}"">
        <Setter Property=""Height"" Value=""22""/>
        <Setter Property=""FocusVisualStyle"" Value=""{x:Null}""/>
        <Setter Property=""Template""><Setter.Value>
            <ControlTemplate TargetType=""{x:Type Slider}"">
                <Border x:Name=""Frame"" BorderBrush=""Transparent"" BorderThickness=""1"" CornerRadius=""5"">
                    <Track x:Name=""PART_Track"" Orientation=""{TemplateBinding Orientation}"" IsDirectionReversed=""{TemplateBinding IsDirectionReversed}"">
                        <Track.DecreaseRepeatButton><RepeatButton Command=""{x:Static Slider.DecreaseLarge}"" Style=""{StaticResource SliderFilledTrack}""/></Track.DecreaseRepeatButton>
                        <Track.Thumb><Thumb Style=""{StaticResource StudioSliderThumb}""/></Track.Thumb>
                        <Track.IncreaseRepeatButton><RepeatButton Command=""{x:Static Slider.IncreaseLarge}"" Style=""{StaticResource SliderRestTrack}""/></Track.IncreaseRepeatButton>
                    </Track>
                </Border>
                <ControlTemplate.Triggers>
                    <Trigger Property=""IsKeyboardFocused"" Value=""True""><Setter TargetName=""Frame"" Property=""BorderBrush"" Value=""{StaticResource Accent}""/></Trigger>
                    <Trigger Property=""IsEnabled"" Value=""False""><Setter TargetName=""Frame"" Property=""Opacity"" Value="".35""/></Trigger>
                </ControlTemplate.Triggers>
            </ControlTemplate>
        </Setter.Value></Setter>
    </Style>

    <Style TargetType=""{x:Type ComboBoxItem}"">
        <Setter Property=""Foreground"" Value=""{StaticResource Ink}""/>
        <Setter Property=""Padding"" Value=""9,7""/>
        <Setter Property=""HorizontalContentAlignment"" Value=""Stretch""/>
        <Setter Property=""Template""><Setter.Value>
            <ControlTemplate TargetType=""{x:Type ComboBoxItem}"">
                <Border x:Name=""ItemFrame"" Background=""Transparent"" CornerRadius=""6"" Padding=""{TemplateBinding Padding}"">
                    <ContentPresenter HorizontalAlignment=""{TemplateBinding HorizontalContentAlignment}"" VerticalAlignment=""Center""/>
                </Border>
                <ControlTemplate.Triggers>
                    <Trigger Property=""IsHighlighted"" Value=""True""><Setter TargetName=""ItemFrame"" Property=""Background"" Value=""#35485C""/></Trigger>
                    <Trigger Property=""IsSelected"" Value=""True""><Setter TargetName=""ItemFrame"" Property=""Background"" Value=""#245268""/></Trigger>
                </ControlTemplate.Triggers>
            </ControlTemplate>
        </Setter.Value></Setter>
    </Style>
    <Style TargetType=""{x:Type ComboBox}"">
        <Setter Property=""Background"" Value=""{StaticResource Surface}""/>
        <Setter Property=""Foreground"" Value=""{StaticResource Ink}""/>
        <Setter Property=""BorderBrush"" Value=""{StaticResource Edge}""/>
        <Setter Property=""MinHeight"" Value=""34""/>
        <Setter Property=""Padding"" Value=""10,5""/>
        <Setter Property=""FocusVisualStyle"" Value=""{x:Null}""/>
        <Setter Property=""MaxDropDownHeight"" Value=""310""/>
        <Setter Property=""Template""><Setter.Value>
            <ControlTemplate TargetType=""{x:Type ComboBox}"">
                <Grid x:Name=""Root"">
                    <ToggleButton x:Name=""DropButton"" Focusable=""False"" Background=""{TemplateBinding Background}""
                                  BorderBrush=""{TemplateBinding BorderBrush}"" IsChecked=""{Binding IsDropDownOpen, RelativeSource={RelativeSource TemplatedParent}, Mode=TwoWay}"">
                        <ToggleButton.Template><ControlTemplate TargetType=""{x:Type ToggleButton}"">
                            <Border x:Name=""ComboFrame"" Background=""{TemplateBinding Background}"" BorderThickness=""1""
                                    BorderBrush=""{TemplateBinding BorderBrush}"" CornerRadius=""8"">
                                <Path Data=""M0,0 L4,4 L8,0"" Stroke=""{StaticResource Muted}"" StrokeThickness=""1.5""
                                      HorizontalAlignment=""Right"" VerticalAlignment=""Center"" Margin=""0,0,12,0""/>
                            </Border>
                            <ControlTemplate.Triggers>
                                <Trigger Property=""IsMouseOver"" Value=""True""><Setter TargetName=""ComboFrame"" Property=""BorderBrush"" Value=""{StaticResource Accent}""/></Trigger>
                                <Trigger Property=""IsChecked"" Value=""True""><Setter TargetName=""ComboFrame"" Property=""BorderBrush"" Value=""{StaticResource Accent}""/></Trigger>
                            </ControlTemplate.Triggers>
                        </ControlTemplate></ToggleButton.Template>
                    </ToggleButton>
                    <ContentPresenter Content=""{TemplateBinding SelectionBoxItem}"" ContentTemplate=""{TemplateBinding SelectionBoxItemTemplate}""
                                      Margin=""11,5,28,5"" VerticalAlignment=""Center"" IsHitTestVisible=""False""/>
                    <Popup x:Name=""PART_Popup"" Placement=""Bottom"" PlacementTarget=""{Binding RelativeSource={RelativeSource TemplatedParent}}""
                           IsOpen=""{TemplateBinding IsDropDownOpen}"" AllowsTransparency=""True"" Focusable=""False"" PopupAnimation=""Fade"">
                        <Border Background=""#202D3B"" BorderBrush=""{StaticResource Edge}"" BorderThickness=""1"" CornerRadius=""8"" Padding=""4""
                                MinWidth=""{Binding ActualWidth, RelativeSource={RelativeSource TemplatedParent}}"" MaxHeight=""{TemplateBinding MaxDropDownHeight}"">
                            <ScrollViewer Style=""{StaticResource StudioScroll}"" VerticalScrollBarVisibility=""Auto"" HorizontalScrollBarVisibility=""Disabled"">
                                <ItemsPresenter KeyboardNavigation.DirectionalNavigation=""Contained""/>
                            </ScrollViewer>
                        </Border>
                    </Popup>
                </Grid>
                <ControlTemplate.Triggers>
                    <Trigger Property=""IsKeyboardFocused"" Value=""True""><Setter TargetName=""DropButton"" Property=""BorderBrush"" Value=""{StaticResource Accent}""/></Trigger>
                    <Trigger Property=""IsEnabled"" Value=""False""><Setter TargetName=""Root"" Property=""Opacity"" Value="".35""/></Trigger>
                </ControlTemplate.Triggers>
            </ControlTemplate>
        </Setter.Value></Setter>
    </Style>

    <Style TargetType=""{x:Type TextBox}"">
        <Setter Property=""Foreground"" Value=""{StaticResource Ink}""/>
        <Setter Property=""Background"" Value=""{StaticResource Surface}""/>
        <Setter Property=""BorderBrush"" Value=""{StaticResource Edge}""/>
        <Setter Property=""CaretBrush"" Value=""{StaticResource Ink}""/>
        <Setter Property=""Padding"" Value=""10,7""/>
        <Setter Property=""SelectionBrush"" Value=""#32849A""/>
        <Setter Property=""Template""><Setter.Value>
            <ControlTemplate TargetType=""{x:Type TextBox}"">
                <Border x:Name=""TextFrame"" Background=""{TemplateBinding Background}"" BorderBrush=""{TemplateBinding BorderBrush}""
                        BorderThickness=""1"" CornerRadius=""8"" Padding=""{TemplateBinding Padding}"">
                    <ScrollViewer x:Name=""PART_ContentHost""/>
                </Border>
                <ControlTemplate.Triggers>
                    <Trigger Property=""IsKeyboardFocused"" Value=""True""><Setter TargetName=""TextFrame"" Property=""BorderBrush"" Value=""{StaticResource Accent}""/></Trigger>
                    <Trigger Property=""IsEnabled"" Value=""False""><Setter TargetName=""TextFrame"" Property=""Opacity"" Value="".35""/></Trigger>
                </ControlTemplate.Triggers>
            </ControlTemplate>
        </Setter.Value></Setter>
    </Style>
</ResourceDictionary>";
    }
}
