// 
// CompletionListFilter.cs
//  
// Author:
//       Mike Krüger <mkrueger@novell.com>
// 
// Copyright (c) 2009 Novell, Inc (http://www.novell.com)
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

namespace MonoDevelop.Ide.CodeCompletion
{
	[Obsolete ("Use the Microsoft.VisualStudio.Language.Intellisense.AsyncCompletion APIs")]
	public class CategorizedCompletionItems
	{
		public CompletionCategory CompletionCategory {
			get;
			set;
		}

		System.Collections.Generic.List<int> items = new System.Collections.Generic.List<int> ();
		public List<int> Items {
			get { return items; }
			set { items = value; }
		}

		internal IListDataProvider DataProvider { get; set; }
	}

	[Obsolete ("Use the Microsoft.VisualStudio.Language.Intellisense.AsyncCompletion APIs")]
	public class CompletionListFilterInput
	{
		public ICompletionDataList DataList { get; }
		public IReadOnlyList<int> FilteredItems { get; }
		public string OldCompletionString { get; }
		public string CompletionString { get; }
		internal Action<string> Tracer { get; set; }

		public CompletionListFilterInput (ICompletionDataList dataList, IReadOnlyList<int> filteredItems, string oldCompletionString, string completionString)
		{
			DataList = dataList;
			FilteredItems = filteredItems;
			OldCompletionString = oldCompletionString;
			CompletionString = completionString;
		}
	}

	[Obsolete ("Use the Microsoft.VisualStudio.Language.Intellisense.AsyncCompletion APIs")]
	public class CompletionListFilterResult
	{
		public readonly List<CategorizedCompletionItems> CategorizedItems;
		public readonly List<int> FilteredItems;

		public CompletionListFilterResult (List<int> filteredItems)
		{
			FilteredItems = filteredItems;
		}

		public CompletionListFilterResult (List<int> filteredItems, List<CategorizedCompletionItems> categorizedItems)
		{
			CategorizedItems = categorizedItems;
			FilteredItems = filteredItems;
		}
	}
}
