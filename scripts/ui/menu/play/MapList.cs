using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

public partial class MapList : Panel, ISkinnable
{
    public static MapList Instance;

    public enum ListLayout
    {
        List,
        Grid,
    }

    public enum SortType
    {
        Alphabetical,
        Difficulty,
        Mappers,
    }

    [ExportGroup("Layout")]
    [Export]
    public ListLayout Layout = ListLayout.List;

    [Export]
    public float Spacing = 10;

    [ExportGroup("Button Sizing")]
    [Export]
    public float WideButtonMinimumSize = 90;

    [Export]
    public float WideButtonHoveredSize = 10;

    [Export]
    public float WideButtonSelectedSize = 20;

    [Export]
    public float SquareButtonMinimumSize = 140;

    [Export]
    public float SquareButtonHoveredSize = 5;

    [Export]
    public float SquareButtonSelectedSize = 10;

    [ExportGroup("Scrolling")]
    [Export]
    public float ScrollStep = 1500;

    [Export]
    public float ScrollFriction = 20;

    [Export]
    public float ScrollElasticity = 0.02f;

    public double ScrollLength = 0;
    public double ScrollMomentum = 0;
    public double TargetScroll = 0;
    public double Scroll = 0;
    public bool DragScroll = false;
    public bool MouseScroll = false;
    public bool DisplaySelectionCursor = false;
    public string SearchQuery = "";
    public string AuthorQuery = "";
    public Bindable<bool> Ascending = new(true);
    public Bindable<SortType> Sorting = new(SortType.Alphabetical);

    /// <summary>
    /// Queried and ordered maps to display in the list
    /// </summary>
    public List<Map> Maps = [];

    private TextureRect mask;
    private TextureRect selectionCursor;
    private Panel scrollBar;
    private Panel scrollBarMain;
    private TextureRect scrollBarMainTop;
    private TextureRect scrollBarMainMiddle;
    private TextureRect scrollBarMainBottom;
    private Panel scrollBarBackground;
    private TextureRect scrollBarBackgroundTop;
    private TextureRect scrollBarBackgroundMiddle;
    private TextureRect scrollBarBackgroundBottom;
    private VBoxContainer collectionPanel;
    private HBoxContainer collectionHeader;
    private Button collectionBackButton;
    private Label collectionTitle;
    private ScrollContainer collectionScroll;
    private GridContainer collectionGrid;
    private ColorRect collectionDivider;

    private readonly PackedScene mapButtonContainerTemplate = ResourceLoader.Load<PackedScene>("res://prefabs/map_button_container.tscn");
    private readonly PackedScene mapButtonWideTemplate = ResourceLoader.Load<PackedScene>("res://prefabs/map_button_wide.tscn");
    private readonly PackedScene mapButtonSquareTemplate = ResourceLoader.Load<PackedScene>("res://prefabs/map_button_square.tscn");

    private Dictionary<int, HBoxContainer> containers = [];
    private Stack<HBoxContainer> containerCache = [];
    private Dictionary<string, MapButton> mapButtons = [];
    private Stack<MapButton> mapButtonCache = [];
    private MapButton hoveredButton;
    private string selectedMapID;
    private float buttonMinSize = 0;
    private float buttonHoverSize = 0;
    private float buttonSelectSize = 0;
    private int buttonsPerContainer = 1;
    private Vector2 lastMousePos = Vector2.Zero;
    private float dragDistance = 0;
    private MapCollection selectedCollection;
    private float collectionSectionHeight;

    public override void _Ready()
    {
        Instance = this;

        mask = GetNode<TextureRect>("Mask");
        selectionCursor = GetNode<TextureRect>("SelectionCursor");
        scrollBar = GetNode<Panel>("ScrollBar");
        scrollBarMain = scrollBar.GetNode<Panel>("Main");
        scrollBarMainTop = scrollBarMain.GetNode<TextureRect>("Top");
        scrollBarMainMiddle = scrollBarMain.GetNode<TextureRect>("Middle");
        scrollBarMainBottom = scrollBarMain.GetNode<TextureRect>("Bottom");
        scrollBarBackground = scrollBar.GetNode<Panel>("Background");
        scrollBarBackgroundTop = scrollBarBackground.GetNode<TextureRect>("Top");
        scrollBarBackgroundMiddle = scrollBarBackground.GetNode<TextureRect>("Middle");
        scrollBarBackgroundBottom = scrollBarBackground.GetNode<TextureRect>("Bottom");

        createCollectionPanel();
        Sorting.ValueChanged += (_, _) => Sort();
        Ascending.ValueChanged += (_, _) => Sort();

        MouseExited += () =>
        {
            toggleSelectionCursor(false);
        };
        Resized += () =>
        {
            refreshCollectionSection();
            clear();
        };
        SkinManager.Instance.Loaded += UpdateSkin;
        MapParser.Instance.MapsImportFinished += maps =>
        {
            if (maps.Length > 0)
            {
                MapCache.Load(false);
                UpdateMaps();
                Select(maps[0]);
            }
        };
        MapManager.MapsInitialized += _ => Callable.From(UpdateMaps).CallDeferred();

        MapManager.MapUpdated += map => Callable.From(UpdateMaps).CallDeferred();

        MapManager.MapDeleted += map =>
        {
            if (selectedMapID == map.Name)
            {
                selectedMapID = null;
                if (MapManager.Maps.Count > 0)
                {
                    Callable.From(() => Select(MapManager.Maps[0], false)).CallDeferred();
                }
            }

            Callable
                .From(() =>
                {
                    clear();
                    UpdateMaps();
                })
                .CallDeferred();
        };

        Callable.From(UpdateMaps).CallDeferred();

        UpdateLayout(Layout);
        refreshCollectionSection();
        UpdateSkin();
    }

    public override void _Process(double delta)
    {
        buttonsPerContainer = Layout == ListLayout.List ? 1 : Math.Max(1, (int)(Size.X / (buttonMinSize + Spacing)));
        float viewportHeight = mask.Size.Y;

        float scrollElasticOffset = 0;

        if ((TargetScroll <= 0 && ScrollMomentum < 0) || (TargetScroll >= ScrollLength && ScrollMomentum > 0))
        {
            scrollElasticOffset = (float)(ScrollMomentum * ScrollElasticity);
        }

        double mapContentHeight = Maps.Count > 0
            ? Math.Ceiling(Maps.Count / (double)buttonsPerContainer) * (buttonMinSize + Spacing) - Spacing
            : 0;
        ScrollLength = Math.Max(0, collectionSectionHeight + mapContentHeight - viewportHeight) + buttonHoverSize + buttonSelectSize;
        ScrollMomentum = Mathf.Lerp(ScrollMomentum, 0.0, Math.Min(1, ScrollFriction * delta));

        if (Layout == ListLayout.Grid)
        {
            ScrollLength += buttonMinSize + buttonHoverSize + buttonSelectSize;
        }

        Vector2 mousePos = DisplayServer.MouseGetPosition();

        if (DragScroll && IsVisibleInTree())
        {
            float dragDelta = (lastMousePos.Y - mousePos.Y) * 30;

            ScrollMomentum += dragDelta;
            dragDistance += Math.Abs(dragDelta);
        }

        lastMousePos = mousePos;

        if (MouseScroll)
        {
            float t = Mathf.InverseLerp(
                scrollBarMain.GlobalPosition.Y + scrollBarMain.Size.Y / 2,
                scrollBarMain.GlobalPosition.Y + scrollBarMain.Size.Y - scrollBarMain.Size.Y / 2,
                GetViewport().GetMousePosition().Y
            );
            TargetScroll = Mathf.Lerp(TargetScroll, ScrollLength * Math.Clamp(t, 0, 1), Math.Min(1, 24 * delta));
        }
        else
        {
            TargetScroll = Math.Clamp(TargetScroll + ScrollMomentum * delta, 0, ScrollLength) + scrollElasticOffset;
        }

        Scroll = Mathf.Lerp(Scroll, TargetScroll, Math.Min(1, 12 * delta));
        collectionPanel.OffsetTop = -(float)Scroll;
        collectionPanel.OffsetBottom = collectionSectionHeight - (float)Scroll;

        scrollBarMain.AnchorTop = (float)Math.Max(0, (TargetScroll - scrollElasticOffset) / (ScrollLength + viewportHeight));
        scrollBarMain.AnchorBottom = (float)Math.Min(1, scrollBarMain.AnchorTop + viewportHeight / (ScrollLength + viewportHeight));

        HBoxContainer lastContainer = null;
        List<HBoxContainer> drawnContainers = [];
        List<float> containerSizeOffsets = [];
        int firstIndex = -1;
        float upOffset = 0;
        float downOffset = 0;

        for (int i = 0; i < Maps.Count; i++)
        {
            int containerIndex = i / buttonsPerContainer;
            Map map = Maps[i];
            float top = collectionSectionHeight + containerIndex * (buttonMinSize + Spacing) - (float)Scroll;
            float bottom = top + buttonMinSize;
            bool display = top < viewportHeight && bottom > 0;
            MapButton button = mapButtons.TryGetValue(map.Name, out MapButton value) ? value : null;

            // Cache/ignore if outside map list

            if (!display)
            {
                if (button != null)
                {
                    var parentContainer = button.Container;

                    foreach (MapButton buttonSibling in parentContainer.GetChildren().Cast<MapButton>())
                    {
                        buttonSibling.Container = null;

                        if (buttonSibling == hoveredButton)
                        {
                            hoveredButton = null;
                        }

                        mapButtons.Remove(buttonSibling.Map.Name);
                        mapButtonCache.Push(buttonSibling);
                        parentContainer.RemoveChild(buttonSibling);
                        buttonSibling.Deselect();
                        buttonSibling.UpdateOutline(0f, 0f);
                    }

                    if (parentContainer.GetParent() == mask)
                    {
                        mask.RemoveChild(parentContainer);
                    }

                    containers.Remove(containerIndex);
                    containerCache.Push(parentContainer);
                }

                continue;
            }

            // Everything must be rendered from here

            if (!containers.TryGetValue(containerIndex, out HBoxContainer container))
            {
                container = containerCache.Count > 0 ? containerCache.Pop() : mapButtonContainerTemplate.Instantiate<HBoxContainer>();

                container.AddThemeConstantOverride("separation", (int)Spacing);
                containers[containerIndex] = container;
                mask.AddChild(container);
            }

            if (button == null)
            {
                button =
                    mapButtonCache.Count > 0
                        ? mapButtonCache.Pop()
                        : setupButton(
                            Layout == ListLayout.List
                                ? mapButtonWideTemplate.Instantiate<MapButtonWide>()
                                : mapButtonSquareTemplate.Instantiate<MapButtonSquare>()
                        );

                button.ListIndex = i;
                button.Container = container;
                mapButtons[map.Name] = button;
                container.AddChild(button);
                button.UpdateInfo(map, map.Name == selectedMapID);
            }

            if (container != lastContainer)
            {
                drawnContainers.Add(container);

                if (firstIndex == -1)
                {
                    firstIndex = containerIndex;
                }

                float sizeOffset = container.Size.Y > 0 ? container.Size.Y - buttonMinSize : 0;

                downOffset += sizeOffset;
                containerSizeOffsets.Add(sizeOffset);

                lastContainer = container;
            }
        }

        Vector2 selectionCursorPos = new(-80, selectionCursor.Position.Y);

        if (IsInstanceValid(hoveredButton) && hoveredButton != null && hoveredButton.IsInsideTree())
        {
            selectionCursorPos = new(
                DisplaySelectionCursor ? hoveredButton.Holder.Position.X - 60 : -80,
                Math.Clamp(
                    mask.Position.Y + hoveredButton.Container.Position.Y + hoveredButton.Size.Y / 2 - selectionCursor.Size.Y / 2,
                    mask.Position.Y,
                    mask.Position.Y + viewportHeight
                )
            );
        }

        selectionCursor.Position = selectionCursor.Position.Lerp(selectionCursorPos, (float)Math.Min(1, 8 * delta));
        selectionCursor.Rotation = -selectionCursor.Position.Y / 60;

        for (int i = 0; i < drawnContainers.Count; i++)
        {
            int index = i + firstIndex;
            var container = drawnContainers[i];

            float sizeOffset = containerSizeOffsets[i];
            float indexOffset = index * (buttonMinSize + Spacing);
            float top =
                collectionSectionHeight
                + indexOffset
                - (float)Scroll
                + (buttonMinSize + buttonHoverSize + buttonSelectSize) / 2;

            downOffset -= sizeOffset;
            top += (upOffset - downOffset) / 2;
            upOffset += sizeOffset;

            container.ZIndex = index == 0 || index == Math.Ceiling(Maps.Count / (float)buttonsPerContainer) - 1 ? 1 : 0;
            container.Position = new(container.Position.X, top);
            container.OffsetBottom = container.OffsetTop;
            container.OffsetLeft = 0;
            container.OffsetRight = 0;

            foreach (MapButton button in container.GetChildren().Cast<MapButton>())
            {
                button.LightPosition = DisplaySelectionCursor
                    ? selectionCursor.GlobalPosition
                    : new(-10000, mask.Position.Y + viewportHeight / 2);
            }
        }
    }

    public override void _Input(InputEvent @event)
    {
        if (@event is InputEventKey eventKey && eventKey.Pressed)
        {
            switch (eventKey.Keycode)
            {
                case Key.F2:
                    shuffle();
                    break;
                case Key.Space:
                    Control focused = GetViewport().GuiGetFocusOwner();

                    if (Lobby.Map != null && IsVisibleInTree() && focused is not LineEdit)
                    {
                        Game.Play(Lobby.Map, Lobby.Speed, Lobby.StartFrom, Lobby.CameraMode, Lobby.Modifiers);
                    }
                    break;
            }
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton mouseButton && !mouseButton.CtrlPressed && !mouseButton.AltPressed && !mouseButton.ShiftPressed)
        {
            switch (mouseButton.ButtonIndex)
            {
                case MouseButton.Left:
                    DragScroll = mouseButton.Pressed;
                    if (DragScroll)
                    {
                        dragDistance = 0;
                    }
                    break;
                case MouseButton.Right:
                    MouseScroll = mouseButton.Pressed;
                    if (MouseScroll)
                    {
                        dragDistance = 0;
                    }
                    break;
                case MouseButton.WheelDown:
                    ScrollMomentum += ScrollStep;
                    break;
                case MouseButton.WheelUp:
                    ScrollMomentum -= ScrollStep;
                    break;
            }
        }
    }

    /// <returns>
    /// Whether or not the selected map has changed.
    /// </returns>
    public bool Select(Map map, bool playIfPreSelected = true)
    {
        bool changed = selectedMapID == null || selectedMapID != map.Name;

        if (changed)
        {
            MapManager.Select(map);
            SceneManager.Space?.UpdateMap(map);
            SoundManager.StartMapSelectionPlayback(map);

            if (selectedMapID != null && mapButtons.TryGetValue(selectedMapID, out var oldButton))
            {
                oldButton.Deselect();
                oldButton.UpdateOutline(0f);
            }
        }

        if (!changed && playIfPreSelected)
        {
            Game.Play(Lobby.Map, Lobby.Speed, Lobby.StartFrom, Lobby.CameraMode, Lobby.Modifiers);
        }

        selectedMapID = map.Name;

        Focus(map);

        return changed;
    }

    public void Focus(Map map)
    {
        TargetScroll =
            collectionSectionHeight
            + Maps.FindIndex(otherMap => otherMap.Name == map.Name) / buttonsPerContainer * (buttonMinSize + Spacing)
            + buttonMinSize / 2
            - mask.Size.Y / 2;

        if (SceneManager.Scene is MainMenu mainMenu)
        {
            mainMenu.Transition(mainMenu.PlayMenu);
        }
    }

    public void Sort()
    {
        List<Map> orderedMaps;

        switch (Sorting.Value)
        {
            case SortType.Difficulty:
                orderedMaps = [.. Maps.OrderBy(map => map.Difficulty)];
                break;

            case SortType.Mappers:
                orderedMaps =
                [
                    .. Maps.OrderBy(map =>
                    {
                        string[] mappers = map.Mappers?.Length == 0 ? map.PrettyMappers.Split(", ") : map.Mappers;
                        return mappers.Order().First();
                    }),
                ];
                break;

            default:
                orderedMaps = [.. Maps.OrderBy(map => map.PrettyTitle)];
                break;
        }

        if (!Ascending.Value)
        {
            orderedMaps.Reverse();
        }

        Maps = [.. orderedMaps.Where(map => map.Favorite)];
        Maps.AddRange(orderedMaps.Where(map => !map.Favorite));

        clear();
    }

    public void Search(string query = "", string author = "")
    {
        SearchQuery = query ?? SearchQuery;
        AuthorQuery = author ?? AuthorQuery;

        UpdateMaps();
    }

    public void UpdateMaps()
    {
        Maps.Clear();

        List<Map> queried =
        [
            .. MapManager.Maps.Where(x =>
                (selectedCollection == null || x.Collection == selectedCollection.Id)
                && x.PrettyTitle.Contains(SearchQuery, StringComparison.CurrentCultureIgnoreCase)
                && x.PrettyMappers.Contains(AuthorQuery, StringComparison.CurrentCultureIgnoreCase)
            ),
        ];
        List<Map> unfavorited = [];

        foreach (Map map in queried)
        {
            (map.Favorite ? Maps : unfavorited).Add(map);
        }

        foreach (Map map in unfavorited)
        {
            Maps.Add(map);
        }

        Sort();
        refreshCollectionSection();
        clear();
    }

    public void UpdateLayout(ListLayout layout)
    {
        if (Layout != layout)
        {
            Layout = layout;
            Scroll = 0;
            TargetScroll = 0;
        }

        buttonMinSize = layout == ListLayout.List ? WideButtonMinimumSize : SquareButtonMinimumSize;
        buttonHoverSize = layout == ListLayout.List ? WideButtonHoveredSize : SquareButtonHoveredSize;
        buttonSelectSize = layout == ListLayout.List ? WideButtonSelectedSize : SquareButtonSelectedSize;

        refreshCollectionSection();
        clear();
    }

    public void UpdateSkin(SkinProfile skin = null)
    {
        skin ??= SkinManager.Instance.Skin;

        mask.Texture = skin.MapListMaskImage;
        selectionCursor.Texture = skin.MapListSelectionCursorImage;
        scrollBarMainTop.Texture = skin.MapListScrollBarTopImage;
        scrollBarMainMiddle.Texture = skin.MapListScrollBarMiddleImage;
        scrollBarMainBottom.Texture = skin.MapListScrollBarBottomImage;
        scrollBarBackgroundTop.Texture = skin.MapListScrollBarBackgroundTopImage;
        scrollBarBackgroundMiddle.Texture = skin.MapListScrollBarBackgroundMiddleImage;
        scrollBarBackgroundBottom.Texture = skin.MapListScrollBarBackgroundBottomImage;
    }

    private MapButton setupButton(MapButton button)
    {
        button.MinimumSize = buttonMinSize;
        button.HoveredSizeOffset = buttonHoverSize;
        button.SelectedSizeOffset = buttonSelectSize;

        button.MouseHovered += (hovered) =>
        {
            if (hovered)
            {
                hoveredButton = button;
                if (Layout == ListLayout.List)
                {
                    toggleSelectionCursor(true);
                }
            }

            if (button.Map != null && button.Map.Name != selectedMapID)
            {
                button.UpdateOutline(hovered ? 0.5f : 0);
            }
        };
        button.Pressed += () =>
        {
            if (button.CollectionEntry != null)
            {
                openCollection(button.CollectionEntry);
            }
            else if (button.Map != null && dragDistance < 500 && Select(button.Map))
            {
                button.Select();
                button.UpdateOutline(1.0f);
            }
        };

        return button;
    }

    private void createCollectionPanel()
    {
        collectionPanel = new VBoxContainer
        {
            Name = "CollectionPanel",
            AnchorRight = 1,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            OffsetRight = -12,
            Theme = Theme,
            ZIndex = 2,
        };
        mask.AddChild(collectionPanel);

        collectionHeader = new HBoxContainer
        {
            CustomMinimumSize = new Vector2(0, 36),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        collectionBackButton = new Button
        {
            Text = "‹ Collections",
            CustomMinimumSize = new Vector2(120, 0),
            FocusMode = Control.FocusModeEnum.None,
            Theme = Theme,
        };
        collectionBackButton.Pressed += closeCollection;
        collectionTitle = new Label
        {
            VerticalAlignment = VerticalAlignment.Center,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            Theme = Theme,
        };
        collectionHeader.AddChild(collectionBackButton);
        collectionHeader.AddChild(collectionTitle);
        collectionPanel.AddChild(collectionHeader);

        collectionScroll = new ScrollContainer
        {
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Disabled,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.Fill,
        };
        collectionGrid = new GridContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        collectionScroll.AddChild(collectionGrid);
        collectionPanel.AddChild(collectionScroll);

        collectionDivider = new ColorRect
        {
            Color = new Color(1, 1, 1, 0.25f),
            CustomMinimumSize = new Vector2(0, 1),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        collectionPanel.AddChild(collectionDivider);
    }

    private void refreshCollectionSection()
    {
        if (collectionPanel == null || !IsInstanceValid(collectionPanel))
        {
            return;
        }

        if (selectedCollection != null)
        {
            selectedCollection = OstCollectionManager.Find(selectedCollection.Id);
        }

        IReadOnlyList<MapCollection> collections = OstCollectionManager.Collections;
        bool showCollectionList = selectedCollection == null && collections.Count > 0;
        bool showFolderHeader = selectedCollection != null;
        if (!showCollectionList && !showFolderHeader)
        {
            collectionPanel.Visible = false;
            collectionSectionHeight = 0;
            return;
        }

        collectionPanel.Visible = true;
        collectionHeader.Visible = showCollectionList || showFolderHeader;
        collectionBackButton.Visible = showFolderHeader;
        collectionTitle.Text = showFolderHeader
            ? $"{selectedCollection.Name} — {selectedCollection.Creator}"
            : "Collections";
        collectionScroll.Visible = showCollectionList;

        foreach (Node child in collectionGrid.GetChildren())
        {
            collectionGrid.RemoveChild(child);
            child.QueueFree();
        }

        float sectionHeight;
        if (showCollectionList)
        {
            int columns = Layout == ListLayout.List ? 1 : Math.Max(1, (int)((Size.X - 12) / (buttonMinSize + Spacing)));
            collectionGrid.Columns = columns;
            int rows = (int)Math.Ceiling(collections.Count / (double)columns);
            float rowHeight = buttonMinSize + Spacing;
            float contentHeight = Math.Max(0, rows * rowHeight - Spacing);
            collectionScroll.CustomMinimumSize = new Vector2(0, contentHeight);
            collectionGrid.CustomMinimumSize = new Vector2(0, contentHeight);

            foreach (MapCollection collection in collections)
            {
                MapButton button = Layout == ListLayout.List
                    ? mapButtonWideTemplate.Instantiate<MapButtonWide>()
                    : mapButtonSquareTemplate.Instantiate<MapButtonSquare>();
                button.MinimumSize = buttonMinSize;
                button.HoveredSizeOffset = buttonHoverSize;
                button.SelectedSizeOffset = buttonSelectSize;
                collectionGrid.AddChild(button);
                button.UpdateCollectionInfo(collection);
                button.MouseHovered += hovered => button.UpdateOutline(hovered ? 0.5f : 0);
                button.Pressed += () => openCollection(collection);
            }

            sectionHeight = collectionHeader.CustomMinimumSize.Y + contentHeight + Spacing + collectionDivider.CustomMinimumSize.Y + 8;
        }
        else
        {
            collectionGrid.CustomMinimumSize = Vector2.Zero;
            collectionScroll.CustomMinimumSize = Vector2.Zero;
            sectionHeight = collectionHeader.CustomMinimumSize.Y + Spacing + collectionDivider.CustomMinimumSize.Y + 8;
        }

        collectionPanel.CustomMinimumSize = new Vector2(0, sectionHeight);
        collectionPanel.OffsetBottom = sectionHeight;
        collectionSectionHeight = sectionHeight;
    }

    private void openCollection(MapCollection collection)
    {
        selectedCollection = collection;
        Scroll = 0;
        TargetScroll = 0;
        refreshCollectionSection();
        UpdateMaps();
    }

    private void closeCollection()
    {
        selectedCollection = null;
        Scroll = 0;
        TargetScroll = 0;
        refreshCollectionSection();
        UpdateMaps();
    }

    private void toggleSelectionCursor(bool display)
    {
        if (DisplaySelectionCursor == display)
        {
            return;
        }

        DisplaySelectionCursor = display;

        if (display && hoveredButton != null)
        {
            selectionCursor.Position = new(selectionCursor.Position.X, hoveredButton.Position.Y);
        }

        Tween tween = CreateTween().SetTrans(Tween.TransitionType.Quad).SetParallel();
        tween.TweenProperty(selectionCursor, "modulate", Color.Color8(255, 255, 255, (byte)(display ? 255 : 0)), 0.1);
    }

    private void clear()
    {
        hoveredButton = null;

        foreach (KeyValuePair<string, MapButton> entry in mapButtons)
        {
            entry.Value.QueueFree();
        }
        foreach (MapButton button in mapButtonCache)
        {
            button.QueueFree();
        }
        foreach (KeyValuePair<int, HBoxContainer> entry in containers)
        {
            entry.Value.QueueFree();
        }
        foreach (HBoxContainer container in containerCache)
        {
            container.QueueFree();
        }

        mapButtons.Clear();
        mapButtonCache.Clear();
        containers.Clear();
        containerCache.Clear();
    }

    private void shuffle()
    {
        Maps = [.. Maps.Shuffle()];

        clear();
    }
}
