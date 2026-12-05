/*
 * FILE          : FileDialogService.cs
 * PROJECT       : SENG3020 - Flight Data Management System (Group 4)
 * PROGRAMMER    : Nathanael Agnintedem Tsayem
 * FIRST VERSION : 2026-11-13
 * DESCRIPTION   :
 *    Wraps the Save File dialog so the view model does not open windows itself.
 */

using Microsoft.Win32;

namespace FDMS.GroundTerminal;

//
// INTERFACE   : IFileDialogService
// DESCRIPTION : Asks the user where to save a file.
//
public interface IFileDialogService
{
    // Returns the chosen path, or null if the user cancelled
    string? AskSavePath(string suggestedName);
}

//
// CLASS       : FileDialogService
// DESCRIPTION : WPF SaveFileDialog implementation.
//
public sealed class FileDialogService : IFileDialogService
{
    public string? AskSavePath(string suggestedName)
    {
        var dialog = new SaveFileDialog
        {
            FileName = suggestedName,
            DefaultExt = ".txt",
            Filter = "Text files (*.txt)|*.txt|All files (*.*)|*.*"
        };

        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }
}
