//
// KeyModifiers.cs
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

using System;

namespace MonoDevelop.Components
{
	[Flags]
	public enum KeyModifiers
	{
		None = 0,
		ShiftMask = 1,
		LockMask = 2,
		ControlMask = 4,
		Mod1Mask = 8,
		Mod2Mask = 16,
		Mod3Mask = 32,
		Mod4Mask = 64,
		Mod5Mask = 128,
		Button1Mask = 256,
		Button2Mask = 512,
		Button3Mask = 1024,
		Button4Mask = 2048,
		Button5Mask = 4096,
		ModifierReserved13Mask = 8192,
		ModifierReserved14Mask = 16384,
		ModifierReserved15Mask = 32768,
		ModifierReserved16Mask = 65536,
		ModifierReserved17Mask = 131072,
		ModifierReserved18Mask = 262144,
		ModifierReserved19Mask = 524288,
		ModifierReserved20Mask = 1048576,
		ModifierReserved21Mask = 2097152,
		ModifierReserved22Mask = 4194304,
		ModifierReserved23Mask = 8388608,
		ModifierReserved24Mask = 16777216,
		ModifierReserved25Mask = 33554432,
		SuperMask = 67108864,
		HyperMask = 134217728,
		MetaMask = 268435456,
		ModifierReserved29Mask = 536870912,
		ReleaseMask = 1073741824,
		ModifierMask = 1073750015
	}
}
