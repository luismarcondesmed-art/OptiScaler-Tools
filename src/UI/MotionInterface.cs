using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

internal static partial class Program
{
    // Harbor motion tokens and the only place that starts animations. Templates and layout always hold the final
    // state; an animation just travels from a starting value to it and then lets go (FillBehavior.Stop). With motion
    // off (Windows "Animation effects", or automated runs) every call is a no-op and the interface looks the same.
    static class Motion
    {
        internal const double Fast=120,Normal=180,Hero=400,Stagger=30;
        internal static bool? Override;
        internal static bool Enabled{get{return Override??(!TestMode&&SystemParameters.ClientAreaAnimation);}}
        static bool registered;

        internal static void Register()
        {
            if(registered)return;registered=true;
            EventManager.RegisterClassHandler(typeof(Control),UIElement.MouseEnterEvent,new MouseEventHandler((s,e)=>Hover((Control)s)),true);
            EventManager.RegisterClassHandler(typeof(Control),UIElement.MouseLeaveEvent,new MouseEventHandler((s,e)=>{Hover((Control)s);Release((Control)s);}),true);
            EventManager.RegisterClassHandler(typeof(ButtonBase),UIElement.PreviewMouseLeftButtonDownEvent,new MouseButtonEventHandler((s,e)=>Press((Control)s)),true);
            EventManager.RegisterClassHandler(typeof(ButtonBase),UIElement.PreviewMouseLeftButtonUpEvent,new MouseButtonEventHandler((s,e)=>Release((Control)s)),true);
            EventManager.RegisterClassHandler(typeof(ToggleButton),ToggleButton.CheckedEvent,new RoutedEventHandler((s,e)=>Selected((Control)s)),true);
            EventManager.RegisterClassHandler(typeof(ListBoxItem),ListBoxItem.SelectedEvent,new RoutedEventHandler((s,e)=>Selected((Control)s)),true);
        }

        // Animates from a starting value to whatever the layout, style or trigger currently defines.
        internal static bool From(DependencyObject target,DependencyProperty property,double from,double milliseconds,double delay=0)
        {
            var animatable=target as IAnimatable;
            if(!Enabled||animatable==null)return false;
            double to=(double)animatable.GetAnimationBaseValue(property);
            if(Math.Abs(to-from)<0.0001)return false;
            var animation=new DoubleAnimationUsingKeyFrames{FillBehavior=FillBehavior.Stop};
            animation.KeyFrames.Add(new DiscreteDoubleKeyFrame(from,KeyTime.FromTimeSpan(TimeSpan.Zero)));
            if(delay>0)animation.KeyFrames.Add(new LinearDoubleKeyFrame(from,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(delay))));
            animation.KeyFrames.Add(new SplineDoubleKeyFrame(to,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(delay+milliseconds)),new KeySpline(0.2,0,0,1)));
            animatable.BeginAnimation(property,animation,HandoffBehavior.SnapshotAndReplace);
            return true;
        }

        internal static void Fade(UIElement element,double milliseconds=Fast,double delay=0){if(element!=null)From(element,UIElement.OpacityProperty,0,milliseconds,delay);}

        // Content that arrives: a short fade with a few pixels of upward travel.
        internal static void Enter(UIElement element,double distance=8,double milliseconds=Normal,double delay=0)
        {
            if(element==null||!Enabled)return;
            Fade(element,milliseconds,delay);
            var shift=OwnTransform<TranslateTransform>(element);
            if(shift!=null)From(shift,TranslateTransform.YProperty,distance,milliseconds,delay);
        }

        internal static void EnterAll(IEnumerable<UIElement> elements)
        {
            if(!Enabled)return;int index=0;
            foreach(var element in elements.ToList())Enter(element,8,Normal,Math.Min(index++,6)*Stagger);
        }

        // An element's own mutable transform; an unrelated transform is left alone.
        static T OwnTransform<T>(UIElement element) where T:Transform,new()
        {
            var current=element.RenderTransform as T;
            if(current!=null&&!current.IsFrozen)return current;
            if(element.RenderTransform!=null&&element.RenderTransform!=System.Windows.Media.Transform.Identity&&current==null)return null;
            current=new T();element.RenderTransform=current;return current;
        }

        static UIElement Part(Control control,string name){return control.Template==null?null:control.Template.FindName(name,control) as UIElement;}

        static void Hover(Control control)
        {
            if(!Enabled)return;var part=Part(control,"Hover");if(part==null)return;
            double to=(double)part.GetAnimationBaseValue(UIElement.OpacityProperty);
            From(part,UIElement.OpacityProperty,part.HasAnimatedProperties?part.Opacity:control.IsMouseOver?0:Math.Max(0.6,to),Fast);
        }

        static void Press(Control control)
        {
            if(!Enabled)return;var part=Part(control,"Press");if(part==null)return;
            var scale=OwnTransform<ScaleTransform>(part);if(scale==null)return;
            var down=new DoubleAnimation(0.98,TimeSpan.FromMilliseconds(Fast));
            scale.BeginAnimation(ScaleTransform.ScaleXProperty,down);scale.BeginAnimation(ScaleTransform.ScaleYProperty,down);
        }

        static void Release(Control control)
        {
            var part=Part(control,"Press");var scale=part==null?null:part.RenderTransform as ScaleTransform;
            if(scale==null||scale.IsFrozen||!scale.HasAnimatedProperties)return;
            double now=scale.ScaleX;
            scale.BeginAnimation(ScaleTransform.ScaleXProperty,null);scale.BeginAnimation(ScaleTransform.ScaleYProperty,null);
            From(scale,ScaleTransform.ScaleXProperty,now,Fast);From(scale,ScaleTransform.ScaleYProperty,now,Fast);
        }

        static void Selected(Control control)
        {
            if(!Enabled||!control.IsVisible)return;
            Fade(Part(control,"Selection"));Fade(Part(control,"CheckMark"));
            var indicator=Part(control,"Indicator");
            if(indicator!=null){Fade(indicator);var scale=OwnTransform<ScaleTransform>(indicator);if(scale!=null)From(scale,ScaleTransform.ScaleXProperty,0.3,Normal);}
        }

        // Indeterminate progress: a runner crosses the track. With motion off it rests as a short solid segment.
        internal static void Run(ProgressBar bar)
        {
            bar.ApplyTemplate();
            var runner=Part(bar,"Runner") as FrameworkElement;if(runner==null)return;
            var shift=OwnTransform<TranslateTransform>(runner);if(shift==null)return;
            shift.BeginAnimation(TranslateTransform.XProperty,null);
            if(!Enabled||bar.Visibility!=Visibility.Visible)return;
            double width=Math.Max(400,bar.ActualWidth);
            shift.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(-runner.Width,width,TimeSpan.FromMilliseconds(1400)){RepeatBehavior=RepeatBehavior.Forever,EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut}});
        }
    }

    // Cards in as many equal columns as the width allows, each new card under the shortest column. Column width is
    // capped, so a 21:9 window gains columns instead of stretching fields across the screen.
    sealed class HarborColumns:Panel
    {
        internal double MinColumn=400,MaxColumn=720,Gap=12;internal int MaxColumns=6;

        internal int ColumnsFor(double width)
        {
            int visible=InternalChildren.OfType<UIElement>().Count(x=>x.Visibility!=Visibility.Collapsed);
            int fit=double.IsInfinity(width)?1:(int)Math.Floor((width+Gap)/(MinColumn+Gap));
            return Math.Max(1,Math.Min(Math.Min(MaxColumns,Math.Max(1,visible)),fit));
        }
        double ColumnWidth(double width,int columns)
        {
            if(double.IsInfinity(width))return MaxColumn;
            return Math.Max(0,Math.Min(MaxColumn,(width-Gap*(columns-1))/columns));
        }
        double Place(double width,Action<UIElement,Rect> put)
        {
            int columns=ColumnsFor(width);double column=ColumnWidth(width,columns);var heights=new double[columns];
            foreach(UIElement child in InternalChildren)
            {
                if(child.Visibility==Visibility.Collapsed)continue;
                int target=0;for(int i=1;i<columns;i++)if(heights[i]<heights[target]-1)target=i;
                double top=heights[target]==0?0:heights[target]+Gap;
                put(child,new Rect(target*(column+Gap),top,column,child.DesiredSize.Height));
                heights[target]=top+child.DesiredSize.Height;
            }
            return heights.Max();
        }
        protected override Size MeasureOverride(Size available)
        {
            int columns=ColumnsFor(available.Width);double column=ColumnWidth(available.Width,columns);
            foreach(UIElement child in InternalChildren)child.Measure(new Size(column,double.PositiveInfinity));
            double height=Place(available.Width,(child,area)=>{});
            return new Size(double.IsInfinity(available.Width)?column:Math.Min(available.Width,columns*column+Gap*(columns-1)),height);
        }
        protected override Size ArrangeOverride(Size final)
        {
            Place(final.Width,(child,area)=>child.Arrange(area));return final;
        }
    }

    // A scrolling body with its action bar right underneath: the bar follows short content and stays on screen for long content.
    sealed class BarBelow:Panel
    {
        internal BarBelow(UIElement body,UIElement bar){Children.Add(body);Children.Add(bar);}
        protected override Size MeasureOverride(Size available)
        {
            InternalChildren[1].Measure(available);
            InternalChildren[0].Measure(new Size(available.Width,Math.Max(0,available.Height-InternalChildren[1].DesiredSize.Height)));
            return new Size(Math.Max(InternalChildren[0].DesiredSize.Width,InternalChildren[1].DesiredSize.Width),InternalChildren[0].DesiredSize.Height+InternalChildren[1].DesiredSize.Height);
        }
        protected override Size ArrangeOverride(Size final)
        {
            double bar=InternalChildren[1].DesiredSize.Height,body=Math.Max(0,Math.Min(InternalChildren[0].DesiredSize.Height,final.Height-bar));
            InternalChildren[0].Arrange(new Rect(0,0,final.Width,body));InternalChildren[1].Arrange(new Rect(0,body,final.Width,bar));return final;
        }
    }

    sealed partial class MainWindow
    {
        HarborColumns Columns(double minColumn,int maxColumns,params UIElement[] cards)
        {
            var panel=new HarborColumns{MinColumn=minColumn,MaxColumns=maxColumns};
            foreach(var card in cards){var element=card as FrameworkElement;if(element!=null)element.Margin=new Thickness(0);panel.Children.Add(card);}
            return panel;
        }

        void InitializeMotion()
        {
            Motion.Register();UpdateMotionResources();
            System.ComponentModel.PropertyChangedEventHandler changed=(s,e)=>{if(e.PropertyName=="ClientAreaAnimation")UpdateMotionResources();};
            SystemParameters.StaticPropertyChanged+=changed;Closed+=(s,e)=>SystemParameters.StaticPropertyChanged-=changed;
        }
        void UpdateMotionResources(){Resources["HarborPopupAnimation"]=Motion.Enabled?PopupAnimation.Fade:PopupAnimation.None;}

        // Hidden keeps the 3 px track's place, so starting an operation does not move the page.
        void ShowProgress(bool active)
        {
            progress.Visibility=active?Visibility.Visible:Visibility.Hidden;
            Motion.Run(progress);
        }

        // Dialogs settle in place once they are laid out.
        static void AnimateDialog(Window dialog,UIElement content){dialog.Loaded+=(s,e)=>Motion.Enter(content,4,Motion.Fast);}
    }
}
