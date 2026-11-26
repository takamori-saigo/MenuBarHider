using System.Runtime.InteropServices;

namespace MenuBarHider.Native;

/// <summary>
/// Objective-C блоки (замыкания), которые нужны для completionHandler-ов.
/// Делаем «глобальный» блок без захваченных переменных: это просто структура
/// с указателем на функцию. Его не нужно копировать и освобождать, он живёт всё время.
/// Layout: https://clang.llvm.org/docs/Block-ABI-Apple.html
/// </summary>
internal static unsafe class Block
{
    const int BlockIsGlobal = 1 << 28;
    const int BlockHasSignature = 1 << 30;

    static readonly IntPtr ConcreteGlobalBlock =
        NativeLibrary.GetExport(NativeLibrary.Load("/usr/lib/libSystem.B.dylib"), "_NSConcreteGlobalBlock");

    /// <summary>
    /// Блок вида <c>^(id arg)</c>. <paramref name="signature"/> — его тип в кодировке Objective-C,
    /// например <c>"v16@?0@8"</c> для <c>void (^)(NSError *)</c>.
    /// </summary>
    public static IntPtr CreateGlobal(delegate* unmanaged<IntPtr, IntPtr, void> invoke, string signature)
    {
        // struct Block_descriptor { unsigned long reserved; unsigned long size; const char *signature; }
        var descriptor = (IntPtr*)NativeMemory.Alloc(3, (nuint)IntPtr.Size);
        descriptor[0] = IntPtr.Zero;
        descriptor[1] = 32; // sizeof(Block_literal)
        descriptor[2] = Marshal.StringToCoTaskMemUTF8(signature);

        // struct Block_literal { void *isa; int flags; int reserved; void *invoke; Block_descriptor *descriptor; }
        var block = (byte*)NativeMemory.AllocZeroed(32);
        *(IntPtr*)(block + 0) = ConcreteGlobalBlock;
        *(int*)(block + 8) = BlockIsGlobal | BlockHasSignature;
        *(int*)(block + 12) = 0;
        *(IntPtr*)(block + 16) = (IntPtr)invoke;
        *(IntPtr*)(block + 24) = (IntPtr)descriptor;
        return (IntPtr)block;
    }
}
