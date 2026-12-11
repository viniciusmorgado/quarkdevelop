//
// WatchPad.cs
//
// Copyright (c) 2026 MonoDevelop contributors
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

using System.Collections.Generic;
using System.Xml;
using Mono.Debugging.Client;
using MonoDevelop.Core;
using MonoDevelop.Ide.Gui;

namespace MonoDevelop.Debugger.Modern
{
	sealed class WatchPad : ValuePad, IMementoCapable, ICustomXmlSerializer
	{
		readonly List<string> expressions = new List<string> ();

		public WatchPad () : base (GettextCatalog.GetString ("Watch"), true)
		{
			Controller.ExpressionAdded += OnExpressionAdded;
			Controller.ExpressionChanged += OnExpressionChanged;
			Controller.ExpressionRemoved += OnExpressionRemoved;
		}

		public IReadOnlyList<string> Expressions => expressions;

		public void AddWatch (string expression) => Controller.AddExpression (expression);

		protected override void OnFrameUpdated (StackFrame frame) => RestoreExpressions ();

		protected override void OnValuesChanged () => Controller.ReEvaluateExpressions ();

		void RestoreExpressions ()
		{
			Controller.ExpressionAdded -= OnExpressionAdded;
			try {
				Controller.ClearAll ();
				Controller.AddExpressions (expressions);
			} finally {
				Controller.ExpressionAdded += OnExpressionAdded;
			}
		}

		void OnExpressionAdded (object sender, ExpressionAddedEventArgs e) => expressions.Add (e.Expression);

		void OnExpressionChanged (object sender, ExpressionChangedEventArgs e)
		{
			if (e.Index >= 0 && e.Index < expressions.Count)
				expressions[e.Index] = e.NewExpression;
			else
				expressions.Add (e.NewExpression);
		}

		void OnExpressionRemoved (object sender, ExpressionRemovedEventArgs e)
		{
			if (e.Index >= 0 && e.Index < expressions.Count)
				expressions.RemoveAt (e.Index);
		}

		ICustomXmlSerializer IMementoCapable.Memento {
			get => this;
			set => RestoreExpressions ();
		}

		void ICustomXmlSerializer.WriteTo (XmlWriter writer)
		{
			writer.WriteStartElement ("Values");
			foreach (var expression in expressions)
				writer.WriteElementString ("Value", expression);
			writer.WriteEndElement ();
		}

		ICustomXmlSerializer ICustomXmlSerializer.ReadFrom (XmlReader reader)
		{
			expressions.Clear ();
			reader.MoveToContent ();
			if (reader.IsEmptyElement) {
				reader.Read ();
				return this;
			}
			reader.ReadStartElement ();
			reader.MoveToContent ();
			while (reader.NodeType != XmlNodeType.EndElement) {
				if (reader.NodeType == XmlNodeType.Element) {
					expressions.Add (reader.ReadElementString ());
				} else {
					reader.Skip ();
				}
				reader.MoveToContent ();
			}
			reader.ReadEndElement ();
			return this;
		}

		public override void Dispose ()
		{
			Controller.ExpressionAdded -= OnExpressionAdded;
			Controller.ExpressionChanged -= OnExpressionChanged;
			Controller.ExpressionRemoved -= OnExpressionRemoved;
			base.Dispose ();
		}
	}
}
