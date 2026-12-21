using System;
using System.Collections.Generic;
using System.Text;
using Microsoft.Win32;

namespace ImageViewer.Services
{
    public class FilePicker : IFilePicker
    {
        public string[]? PickFiles(string filter = "Image Files (*.jpg;*.jpeg;*.png)|*.jpg;*.jpeg;*.png|All Files (*.*)|*.*")
        {
            var openFileDialog = new OpenFileDialog
            {
                Title = "选择图片",
                Filter = filter,
                CheckFileExists = true,
                RestoreDirectory = true,
                Multiselect = true
            };

            return openFileDialog.ShowDialog() == true ? openFileDialog.FileNames : null;
        }

        public string? PickSaveFile(string filter, string? suggestedName = null)
        {
            var saveFileDialog = new SaveFileDialog
            {
                Title = "保存图片",
                Filter = filter,
                FileName = suggestedName ?? string.Empty,
                RestoreDirectory = true,
            };
            return saveFileDialog.ShowDialog() == true ? saveFileDialog.FileName : null;
        }
    }
}
