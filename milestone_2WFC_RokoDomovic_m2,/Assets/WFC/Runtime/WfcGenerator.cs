using System;
using System.Collections.Generic;
using System.Diagnostics;
using ProceduralGen.Wfc.Core;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace ProceduralGen.Wfc
{
    // Scene component that runs overlapping WFC on an input image and shows the result on its SpriteRenderer
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class WfcGenerator : MonoBehaviour
    {
        [Tooltip("Small example image. Needs Read/Write enabled, Point filtering and no compression.")]
        [SerializeField] private Texture2D inputImage;

        [SerializeField] private WfcSettings settings = new WfcSettings();

        [Tooltip("One entry per input colour: weight multiplier and walkable flag. The inspector can sync it with the input.")]
        [SerializeField] private List<ColourRule> palette = new List<ColourRule>();

        [SerializeField] private ConstraintSettings constraints = new ConstraintSettings();

        [SerializeField] private ConnectivitySettings connectivity = new ConnectivitySettings();

        [Header("Regenerate Region")]
        [Tooltip("Area of the output (in pixels, from the bottom-left) rebuilt by 'Regenerate Region'. " +
                 "Everything outside it is kept. Uses the settings of the last full generation.")]
        [SerializeField] private RectInt regenerateArea = new RectInt(8, 8, 16, 16);

        [Header("Display")]
        [SerializeField, Min(0.01f)] private float pixelsPerUnit = 8f;
        [Tooltip("While animating, colour undecided cells with the average of their remaining options.")]
        [SerializeField] private bool showSuperposition = true;
        [SerializeField] private Color undecidedColor = new Color(0.12f, 0.12f, 0.14f, 1f);

        [Header("Playback")]
        [SerializeField] private bool generateOnStart = true;
        [Tooltip("Animate generation step by step instead of producing the result in one go.")]
        [SerializeField] private bool animate = true;
        [Tooltip("Cells collapsed per frame while animating.")]
        [SerializeField, Min(1)] private int stepsPerFrame = 4;

        private SpriteRenderer _spriteRenderer;
        private WfcTextureRenderer _renderer;
        private Sprite _sprite;
        private ConnectivityOptions _connectivityOptions;
        private IReadOnlyList<IWfcConstraint> _runConstraints;
        private string _runName = "Generation";

        public Texture2D InputImage
        {
            get => inputImage;
            set => inputImage = value;
        }

        public WfcSettings Settings => settings;
        public List<ColourRule> Palette => palette;
        public ConstraintSettings Constraints => constraints;
        public ConnectivitySettings Connectivity => connectivity;
        public RectInt RegenerateArea
        {
            get => regenerateArea;
            set => regenerateArea = value;
        }
        public bool Animate => animate;

        public PatternSet Patterns => Setup?.Patterns;
        public WfcSetup Setup { get; private set; }
        public WfcGeneration Generation { get; private set; }

        // Final output of the last finished run
        public WfcResult Result { get; private set; }
        public ConnectivityReport ConnectivityReport { get; private set; }

        public Texture2D OutputTexture => _renderer?.Texture;
        public bool IsAnimating { get; private set; }
        public string StatusMessage { get; private set; } = "Not generated yet.";
        public double LastBuildMilliseconds { get; private set; }
        public double LastSolveMilliseconds { get; private set; }
        public double LastPostProcessMilliseconds { get; private set; }

        public event Action<WfcGenerator> Finished;

        private void OnValidate() => settings.Validate();

        private void Start()
        {
            if (!generateOnStart) return;
            if (animate) BeginAnimated();
            else Generate();
        }

        private void Update()
        {
            if (IsAnimating) Tick();
        }

        private void OnDestroy() => ReleaseOutput();

        // ------------------------------------------------------------------ public controls

        public bool Generate()
        {
            if (!Prepare()) return false;
            return Run(Setup.CreateGeneration(), null, false, "Generation");
        }

        public bool BeginAnimated()
        {
            if (!Prepare()) return false;
            return Run(Setup.CreateGeneration(), null, true, "Generation");
        }

        // Rebuild only the cells covering regenerateArea, keep the rest of the last result
        // Use the patterns and constraints of the last full generation, with a new random seed
        public bool RegenerateRegion(bool animated)
        {
            IsAnimating = false;
            if (Setup == null || Result == null || _renderer == null)
            {
                StatusMessage = "Generate a map first; region regeneration rebuilds part of the last result.";
                return false;
            }

            OutputGrid grid = Result.Grid;
            RectInt area = regenerateArea;
            area.ClampToBounds(new RectInt(0, 0, grid.ImageWidth, grid.ImageHeight));
            if (area.width <= 0 || area.height <= 0)
            {
                StatusMessage = "The regenerate area lies outside the output.";
                return false;
            }

            var free = new bool[grid.Count];
            var covering = new List<CellPixel>();
            for (int y = area.yMin; y < area.yMax; y++)
                for (int x = area.xMin; x < area.xMax; x++)
                {
                    grid.CellsCoveringPixel(x, y, covering);
                    foreach (CellPixel cp in covering) free[cp.Cell] = true;
                }

            int seed = new System.Random().Next();
            var extra = new IWfcConstraint[] { KeepCellsConstraint.AllExcept(Result, free) };
            return Run(Setup.CreateGeneration(seed, extra), extra, animated, "Region regeneration");
        }

        public void Tick() => Advance(stepsPerFrame);

        public void StepOnce()
        {
            if (Generation == null || Generation.State != GenerationState.Running)
            {
                if (Prepare()) Run(Setup.CreateGeneration(), null, true, "Generation");
                IsAnimating = false;
                return;
            }
            Advance(1);
        }

        public void Stop() => IsAnimating = false;

        public bool SyncPaletteWithInput()
        {
            if (inputImage == null || !inputImage.isReadable) return false;
            int[] inputPalette = TextureConversion.ToImageData(inputImage).Palette;
            if (PaletteRules.Matches(inputPalette, palette)) return false;
            palette = PaletteRules.Synced(inputPalette, palette);
            return true;
        }

        // ------------------------------------------------------------------ running

        private bool Run(WfcGeneration generation, IReadOnlyList<IWfcConstraint> runConstraints, bool animated, string name)
        {
            Generation = generation;
            _runConstraints = runConstraints;
            _runName = name;
            LastSolveMilliseconds = 0;
            LastPostProcessMilliseconds = 0;

            if (animated)
            {
                IsAnimating = true;
                Present();
                return true;
            }

            var timer = Stopwatch.StartNew();
            Generation.RunToCompletion();
            LastSolveMilliseconds = timer.Elapsed.TotalMilliseconds;
            Complete();
            return Generation.State == GenerationState.Succeeded;
        }

        private void Advance(int steps)
        {
            if (Generation == null || Generation.State != GenerationState.Running) return;

            var timer = Stopwatch.StartNew();
            for (int i = 0; i < steps; i++)
                if (Generation.Step() != GenerationState.Running) break;
            LastSolveMilliseconds += timer.Elapsed.TotalMilliseconds;

            if (Generation.State == GenerationState.Running)
            {
                Present();
                return;
            }
            IsAnimating = false;
            Complete();
        }

        private void Complete()
        {
            IsAnimating = false;
            if (Generation.State == GenerationState.Succeeded)
            {
                WfcResult raw = WfcResult.FromSolver(Generation.Solver);
                var timer = Stopwatch.StartNew();
                try
                {
                    ConnectivityReport = ConnectivityProcessor.Process(Setup, raw, _connectivityOptions,
                                                                       Generation.Options.Seed, _runConstraints);
                    Result = ConnectivityReport.Result;
                }
                catch (ArgumentException e)
                {
                    Debug.LogError($"[WFC] {e.Message}", this);
                    ConnectivityReport = null;
                    Result = raw;
                }
                LastPostProcessMilliseconds = timer.Elapsed.TotalMilliseconds;
                _renderer.RenderPixels(Result.Pixels);
            }
            else
            {
                _renderer.Render(Generation.Solver, false, undecidedColor);
            }

            StatusMessage = DescribeState();
            Finished?.Invoke(this);
        }

        // ------------------------------------------------------------------ setup

        private bool Prepare()
        {
            IsAnimating = false;
            if (inputImage == null)
            {
                StatusMessage = "Assign an input image.";
                return false;
            }

            try
            {
                settings.Validate();
                if (settings.randomizeSeed)
                    settings.seed = new System.Random().Next();

                var timer = Stopwatch.StartNew();
                ImageData image = TextureConversion.ToImageData(inputImage);

                PatternSet patterns = PatternExtractor.Extract(image, settings.ToExtractionOptions());
                PatternWeighting.ApplyColourMultipliers(patterns, PaletteRules.Multipliers(image.Palette, palette));
                PatternWeighting.ApplyDirectionalBias(patterns, settings.directionalBias, settings.biasStrength);

                AdjacencyRules rules = AdjacencyRules.Build(patterns, settings.overlap);
                Setup = new WfcSetup(patterns, rules, settings.ToGenerationOptions(), BuildConstraints(image.Palette));

                _connectivityOptions = connectivity.ToOptions(image.Palette, PaletteRules.Walkable(image.Palette, palette));
                _connectivityOptions.Validate(image.Palette.Length);
                LastBuildMilliseconds = timer.Elapsed.TotalMilliseconds;
            }
            catch (ArgumentException e)
            {
                Setup = null;
                Generation = null;
                StatusMessage = e.Message;
                Debug.LogError($"[WFC] {e.Message}", this);
                return false;
            }

            Result = null;
            ConnectivityReport = null;
            CreateOutput();
            return true;
        }

        private List<IWfcConstraint> BuildConstraints(int[] inputPalette)
        {
            var list = new List<IWfcConstraint>();
            if (constraints.matchInputEdges != EdgeSides.None)
                list.Add(new EdgeConstraint(constraints.matchInputEdges));

            var painted = new PixelConstraint();
            foreach (PaintedRegion region in constraints.paintedRegions)
            {
                if (!region.enabled || region.area.width <= 0 || region.area.height <= 0) continue;
                int index = PaletteRules.IndexOf(inputPalette, region.colour);
                if (index < 0)
                    throw new ArgumentException($"Painted region colour {PaletteRules.Describe(region.colour)} is not in the input image.");

                var allowed = new bool[inputPalette.Length];
                allowed[index] = true;
                painted.RequireRect(region.area.x, region.area.y, region.area.width, region.area.height, allowed);
            }
            if (painted.Count > 0) list.Add(painted);
            return list;
        }

        // ------------------------------------------------------------------ display

        private void CreateOutput()
        {
            ReleaseOutput();
            OutputGrid grid = OutputGrid.Create(settings.outputWidth, settings.outputHeight, Setup.Patterns.KernelSize,
                                                Setup.Rules.Stride, settings.periodicOutput);
            _renderer = new WfcTextureRenderer(Setup.Patterns, grid);

            Texture2D texture = _renderer.Texture;
            _sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                                    new Vector2(0.5f, 0.5f), pixelsPerUnit);
            _sprite.name = "WFC Output";
            _sprite.hideFlags = HideFlags.DontSave;

            if (_spriteRenderer == null) _spriteRenderer = GetComponent<SpriteRenderer>();
            _spriteRenderer.sprite = _sprite;
        }

        private void Present()
        {
            _renderer.Render(Generation.Solver, showSuperposition, undecidedColor);
            StatusMessage = DescribeState();
        }

        private string DescribeState()
        {
            WfcGeneration g = Generation;
            OutputGrid grid = g.Grid;
            string state;
            switch (g.State)
            {
                case GenerationState.Succeeded: state = $"{_runName}: done"; break;
                case GenerationState.Failed: state = $"{_runName} failed: contradiction in all {g.Options.MaxAttempts} attempts"; break;
                default: state = $"{_runName}: running ({g.Solver.UndecidedCount} cells undecided)"; break;
            }

            string text = $"{state}\n" +
                          $"Attempt {g.Attempt}/{g.Options.MaxAttempts} · seed {g.Options.Seed} · {g.Options.Heuristic} · T {g.Options.Temperature:0.##}\n" +
                          $"{Setup.Patterns.Count} unique patterns · {Setup.Patterns.Palette.Length} colours · {Setup.Constraints.Count} constraint(s)\n" +
                          $"Grid {grid.CellsX}×{grid.CellsY} cells (stride {grid.Stride}) → {grid.ImageWidth}×{grid.ImageHeight} px\n" +
                          $"Build {LastBuildMilliseconds:0} ms · solve {LastSolveMilliseconds:0} ms · post {LastPostProcessMilliseconds:0} ms";
            if (ConnectivityReport != null && g.State == GenerationState.Succeeded)
                text += "\n" + ConnectivityReport.Describe();
            return text;
        }

        private void ReleaseOutput()
        {
            if (_sprite != null)
            {
                if (_spriteRenderer != null && _spriteRenderer.sprite == _sprite) _spriteRenderer.sprite = null;
                if (Application.isPlaying) Destroy(_sprite);
                else DestroyImmediate(_sprite);
                _sprite = null;
            }
            _renderer?.Dispose();
            _renderer = null;
        }

        // ------------------------------------------------------------------ scene view

        private void OnDrawGizmosSelected()
        {
            int width = OutputTexture != null ? OutputTexture.width : settings.outputWidth;
            int height = OutputTexture != null ? OutputTexture.height : settings.outputHeight;

            DrawPixelRect(regenerateArea, width, height, Color.yellow);
            foreach (PaintedRegion region in constraints.paintedRegions)
                if (region.enabled) DrawPixelRect(region.area, width, height, (Color)region.colour);
        }

        private void DrawPixelRect(RectInt rect, int width, int height, Color colour)
        {
            Vector3 Corner(float px, float py) =>
                transform.TransformPoint(new Vector3((px - width * 0.5f) / pixelsPerUnit, (py - height * 0.5f) / pixelsPerUnit, 0f));

            Vector3 a = Corner(rect.xMin, rect.yMin), b = Corner(rect.xMax, rect.yMin);
            Vector3 c = Corner(rect.xMax, rect.yMax), d = Corner(rect.xMin, rect.yMax);
            Gizmos.color = colour;
            Gizmos.DrawLine(a, b);
            Gizmos.DrawLine(b, c);
            Gizmos.DrawLine(c, d);
            Gizmos.DrawLine(d, a);
        }
    }
}
