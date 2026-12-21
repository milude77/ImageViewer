using System;
using System.Collections.Generic;
using System.Text;

namespace ImageViewer.Services
{
    public interface IFilePicker
    {
        string[]? PickFiles(string filter = "Image Files (*.jpg;*.jpeg;*.png)|*.jpg;*.jpeg;*.png|All Files (*.*)|*.*");
        string? PickSaveFile(string filter, string? suggestedName = null);
    }
}
