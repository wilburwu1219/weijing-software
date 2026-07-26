using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KnxDebugger.Models;
using KnxDebugger.Services;

namespace KnxDebugger.ViewModels
{
    /// <summary>空间节点类型（树三级）</summary>
    public enum SpaceNodeType
    {
        /// <summary>建筑（Area）</summary>
        Area,
        /// <summary>楼层（Floor）</summary>
        Floor,
        /// <summary>房间 / 功能页（Room）</summary>
        Room
    }

    /// <summary>
    /// 树节点 ViewModel —— 包装 Area / Floor / Room，提供子节点集合与
    /// 增 / 改 / 复制 / 删 命令（仅在设计模式可用，由父级 ControlPageViewModel 转发到对话框 / 数据服务）。
    /// </summary>
    public partial class SpaceNodeViewModel : ObservableObject
    {
        /// <summary>ID（对应 Area/Floor/Room 的 Id）</summary>
        [ObservableProperty]
        private string _id = string.Empty;

        /// <summary>显示名称</summary>
        [ObservableProperty]
        private string _name = string.Empty;

        /// <summary>节点类型</summary>
        [ObservableProperty]
        private SpaceNodeType _nodeType;

        /// <summary>原始模型对象（Area / Floor / Room）</summary>
        [ObservableProperty]
        private object _model;

        /// <summary>是否选中（TreeView 绑定）</summary>
        [ObservableProperty]
        private bool _isSelected;

        /// <summary>是否展开</summary>
        [ObservableProperty]
        private bool _isExpanded = true;

        /// <summary>子节点集合</summary>
        [ObservableProperty]
        private ObservableCollection<SpaceNodeViewModel> _children = new ObservableCollection<SpaceNodeViewModel>();

        /// <summary>请求“新增子节点”（由父级弹出 SpaceEditDialog）</summary>
        public event Action<SpaceNodeViewModel> RequestAdd;
        /// <summary>请求“编辑本节点”</summary>
        public event Action<SpaceNodeViewModel> RequestEdit;
        /// <summary>请求“删除本节点”</summary>
        public event Action<SpaceNodeViewModel> RequestDelete;
        /// <summary>请求“复制本节点”</summary>
        public event Action<SpaceNodeViewModel> RequestCopy;

        /// <summary>新增子节点</summary>
        [RelayCommand]
        private void Add() => RequestAdd?.Invoke(this);

        /// <summary>编辑本节点</summary>
        [RelayCommand]
        private void Edit() => RequestEdit?.Invoke(this);

        /// <summary>复制本节点</summary>
        [RelayCommand]
        private void Copy() => RequestCopy?.Invoke(this);

        /// <summary>删除本节点（数据操作交由父级 / 数据服务）</summary>
        [RelayCommand]
        private void Delete() => RequestDelete?.Invoke(this);
    }
}
