using System;
using System.Windows.Input;

//这是一个手写RelayCommand的文件
//什么？你问我为什么有toolkit不用？
//那可能会维护到远古项目把
//管他呢，学习一下

namespace ImageViewer.Services
{
    public class RelayCommand:ICommand
    {

        private readonly Action _execute;
        private readonly Func<bool>? _canExecute;

        public RelayCommand(Action execute, Func<bool>? canExecute = null)
        {
            _execute = execute;
            _canExecute = canExecute;
        }

        public event EventHandler? CanExecuteChanged
        {
            add => CommandManager.RequerySuggested += value;
            remove => CommandManager.RequerySuggested -= value;
        }

        public bool CanExecute(object? parameter) => _canExecute?.Invoke() ?? false;
        public void Execute(object? parameter) => _execute();
    }
}
