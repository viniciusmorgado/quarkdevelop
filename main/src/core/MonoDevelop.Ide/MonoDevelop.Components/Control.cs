//
// Control.cs
//
// Author:
//       Lluis Sanchez Gual <lluis@xamarin.com>
//
// Copyright (c) 2014 Xamarin, Inc (http://www.xamarin.com)
//
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
//
// The above copyright notice and this permission notice shall be included in
// all copies or substantial portions of the Software.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN
// THE SOFTWARE.
using System;
using System.Collections.Generic;
using MonoDevelop.Components.Commands;
using System.Runtime.CompilerServices;
using MonoDevelop.Ide.Presentation;

#if MAC
using AppKit;
using MonoDevelop.Components.Mac;
#endif

namespace MonoDevelop.Components
{
	public class Control : IDisposable, ICommandRouter
	{
		internal static ConditionalWeakTable<object, Control> cache = new ConditionalWeakTable<object, Control> ();
		internal object nativeWidget; // TODO: This should be a weak reference, not a strong reference, if we're not passing ownership

		protected Control ()
		{
		}

		protected Control (object widget)
		{
			nativeWidget = widget ?? throw new ArgumentNullException (nameof (widget));
			cache.Add (nativeWidget, this);
		}

		protected virtual object CreateNativeWidget<T> ()
		{
			throw new NotSupportedException ();
		}
	
		public T GetNativeWidget<T> () where T : class
		{
			if (nativeWidget == null) {
				var toCache = this;
				var w = CreateNativeWidget<T> ();
				if (!(w is T)) {
					var temp = w as Control;
					while (temp != null) {
						w = temp.GetNativeWidget<T> ();
						temp = w as Control;
					}
					w = ConvertToType (typeof (T), w);
				}
				var router = NativeWidgets.Host.CreateCommandRouter (w, this, OnNativeWidgetDestroyed);
				if (router != null) {
					nativeWidget = router;
					toCache = NativeWidgets.Host.ToControl (router);
				} else {
					nativeWidget = w;
				}
				if (cache.TryGetValue (nativeWidget, out Control target)) {
					if (target != toCache)
						throw new InvalidOperationException ($"Widget {nativeWidget.GetType ()} has been mapped to multiple controls");
				} else
					cache.Add (nativeWidget, toCache);
			}
			if (nativeWidget is T resultWidget)
				return resultWidget;

			throw new NotSupportedException ($"Cannot get native widget {typeof (T)}");
		}

		public bool TryGetNativeWidget<T> (out T widget) where T : class
		{
			if (nativeWidget is T) {
				widget = GetNativeWidget<T> ();
				return true;
			}
			widget = null;
			return false;
		}

		void OnNativeWidgetDestroyed (object sender, EventArgs args)
		{
			GC.SuppressFinalize (this);
			Dispose (true);
		}

		internal void TrackNativeWidgetDestroyed (object widget)
		{
			NativeWidgets.Host.AddDestroyedHandler (widget, delegate {
				GC.SuppressFinalize (this);
				Dispose (true);
			});
		}

		internal static Control CreateForNativeWidget (object widget)
		{
			return new Control (widget);
		}

		static object ConvertToType (Type t, object w)
		{
			if (t.IsInstanceOfType (w))
				return w;

#if MAC
			if (w is NSView && t == typeof (Gtk.Widget)) {
				var ww = GtkMacInterop.NSViewToGtkWidget ((NSView)w);
				ww.Show ();
				return ww;
			}
			if (w is Gtk.Widget && t == typeof (NSView)) {
				return new GtkEmbed ((Gtk.Widget)w);
			}
#endif
			throw new NotSupportedException ();
		}

#if MAC
		public static implicit operator NSView (Control d)
		{
			return d.GetNativeWidget<NSView> ();
		}

		public static implicit operator Control (NSView d)
		{
			if (d == null)
				return null;

			return GetImplicit<Control, NSView> (d) ?? new Control (d);
		}
#endif

		public static implicit operator Xwt.Widget (Control d)
		{
			if (d is AbstractXwtControl)
				return ((AbstractXwtControl)d).Widget;
			
			var hosted = NativeWidgets.Host.ToXwtWidget (d);
			if (hosted != null)
				return hosted;
#if MAC
			object nativeWidget;
			if (Xwt.Toolkit.CurrentEngine.Type == Xwt.ToolkitType.XamMac && (nativeWidget = d?.GetNativeWidget<NSView> ()) != null) {
				return Xwt.Toolkit.CurrentEngine.WrapWidget (nativeWidget, Xwt.NativeWidgetSizing.DefaultPreferredSize);
			}
#endif
			throw new NotSupportedException ();
		}

		internal static T GetImplicit<T, U> (U native) where T : Control where U : class
		{
			if (cache.TryGetValue (native, out Control target) && target is T ret) {
				return ret;
			}
			return null;
		}

		public virtual void GrabFocus ()
		{
			if (nativeWidget != null)
				NativeWidgets.Host.GrabFocus (nativeWidget);
		}

		public virtual bool HasFocus {
			get {
				return nativeWidget != null && NativeWidgets.Host.HasFocus (nativeWidget);
			}
		}

		public void Dispose ()
		{
#if MAC
			if (!(nativeWidget != null && NativeWidgets.Host.Destroy (nativeWidget)) && nativeWidget is NSView)
				((NSView)nativeWidget).Dispose ();
#else
			if (nativeWidget != null)
				NativeWidgets.Host.Destroy (nativeWidget);
#endif

			Dispose (true);
		}

		protected virtual void Dispose (bool disposing)
		{
			if (nativeWidget != null) {
				cache.Remove (nativeWidget);
				NativeWidgets.Host.RemoveDestroyedHandler (nativeWidget, OnNativeWidgetDestroyed);
			}
		}

		protected virtual object GetNextCommandTarget ()
		{
			return nativeWidget;
		}

		object ICommandRouter.GetNextCommandTarget ()
		{
			return GetNextCommandTarget ();
		}
	}
}

