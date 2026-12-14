using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using Ephemera.NBagOfTricks;
using Ephemera.NBagOfUis;
using Ephemera.MidiLib;


namespace MidiGenerator
{
    public partial class MainForm : Form
    {
        #region Fields
        /// <summary>My logger.</summary>
        readonly Logger _logger = LogManager.CreateLogger("Main");

        /// <summary>User settings.</summary>
        readonly UserSettings _settings;

        /// <summary>Service.</summary>
        readonly MidiManager MM;

        /// <summary>Corresponding channel.</summary>
        MidiOutput _vkeyMout;

        /// <summary>Corresponding channel.</summary>
        MidiOutput _clclMout;
        #endregion

        #region Lifecycle
        /// <summary>
        /// Constructor.
        /// </summary>
        public MainForm()
        {
            ///// Must do this first before anything else. /////
            string appDir = MiscUtils.GetAppDataDir("MidiGenerator", "Ephemera");
            _settings = (UserSettings)SettingsCore.Load(appDir, typeof(UserSettings));

            InitializeComponent();

            MM = new(Controls);

            Icon = Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);

            // Init logging.
            LogManager.MinLevelFile = _settings.FileLogLevel;
            LogManager.MinLevelNotif = _settings.NotifLogLevel;
            LogManager.LogMessage += LogManager_LogMessage;
            LogManager.Run(Path.Combine(appDir, "log.txt"), 50000);

            ///// Configure UI. /////
            toolStrip1.Renderer = new ToolStripCheckBoxRenderer() { SelectedColor = _settings.DrawColor };
            tvInfo.Font = Font;
            tvInfo.Matchers =
            [
                new("ERR", Color.Red),
                new("WRN", Color.Green),
            ];

            btnKillMidi.Click += (_, __) => MM.KillAll();

            MM.MessageReceived += Mgr_MessageReceived;
            //MM.MessageSent += Mgr_MessageSent;

            ///// Init the midi controls. /////
            _vkeyMout = MM.OpenMidiOutput(_settings.OutputDevice, _settings.VkeyChannel.MidiChannel, "Virtual Key");
            MM.Bind(_vkeyMout, vkeyCC);
            // Init ChannelControl.
            vkeyCC.Volume = MidiLibDefs.DEFAULT_VOLUME;
            vkeyCC.State = ChannelState.Normal;
            vkeyCC.DrawColor = _settings.DrawColor;
            vkeyCC.SelectedColor = _settings.SelectedColor;
            vkeyCC.Info1 = $"M{_settings.VkeyChannel.MidiChannel} {_vkeyMout.MidiChannel}";
            vkeyCC.Info2 = $"{_vkeyMout}";
            // vkeyCC.InfoClick += ChannelControl_InfoClick;
            // Init UI surface.
            vkeyControl.MidiChannel = _settings.VkeyChannel.MidiChannel;
            vkeyControl.SendMidi += SendMidiVkey;
            // Set patch.
            MM.SetPatch(_vkeyMout, _settings.VkeyChannel.Patch);
            vkeyCC.Info1 = $"M{_vkeyMout.MidiChannel} {_vkeyMout.MidiChannel}";
            vkeyCC.Info2 = $"{_settings.VkeyChannel.Patch} ({Convert.ToInt32(_settings.VkeyChannel.Patch)}){Environment.NewLine}{_vkeyMout}";

            _clclMout = MM.OpenMidiOutput(_settings.OutputDevice, _settings.ClClChannel.MidiChannel, "Click Clack");
            MM.Bind(_clclMout, clclCC);
            // Init ChannelControl.
            clclCC.Volume = MidiLibDefs.DEFAULT_VOLUME;
            clclCC.State = ChannelState.Normal;
            clclCC.DrawColor = _settings.DrawColor;
            clclCC.SelectedColor = _settings.SelectedColor;
            clclCC.Info1 = $"M{_settings.ClClChannel.MidiChannel} {_clclMout.Name}";
            clclCC.Info2 = $"{_clclMout}";
            // clclCC.InfoClick += ChannelControl_InfoClick;
            // Init UI surface.
            clclControl.MidiChannel = _settings.ClClChannel.MidiChannel;
            clclControl.SendMidi += SendMidiClCl;
            // Set patch.
            MM.SetPatch(_clclMout, _settings.ClClChannel.Patch);
            clclCC.Info1 = $"M{_clclMout.MidiChannel} {_clclMout.MidiChannel}";
            clclCC.Info2 = $"{_settings.ClClChannel.Patch} ({Convert.ToInt32(_settings.ClClChannel.Patch)}){Environment.NewLine}{_clclMout}";

            ///// Finish up. /////
            Location = _settings.FormGeometry.Location;
            Size = _settings.FormGeometry.Size;
        }

        /// <summary>
        /// Configure channels defined in designer.
        /// </summary>
        /// <param name="e"></param>
        protected override void OnLoad(EventArgs e)
        {
            MM.UpdateSoloMute();

            base.OnLoad(e);
        }

        /// <summary>
        /// Midi sender. Adjusts volume as needed.
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        /// <exception cref="MidiLibException"></exception>
        void SendMidiVkey(object? sender, BaseEvent e)
        {
            if (sender is not VirtualKeyboard) throw new MidiLibException("Unknown/null control");

            if (e is NoteOn)
            {
                var non = e as NoteOn;
                // Adjust volume.
                var vol = vkeyCC.Volume * non!.Velocity;
                non.Velocity = MathUtils.Constrain((int)vol, 0, MidiDefs.MAX_MIDI);
            }

            _vkeyMout.Send(e);
        }

        /// <summary>
        /// Midi sender. Adjusts volume as needed.
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        /// <exception cref="MidiLibException"></exception>
        void SendMidiClCl(object? sender, BaseEvent e)
        {
            if (sender is not ClickClack) throw new MidiLibException("Unknown/null control");

            if (e is NoteOn)
            {
                var non = e as NoteOn;
                // Adjust volume.
                var vol = clclCC.Volume * non!.Velocity;
                non.Velocity = MathUtils.Constrain((int)vol, 0, MidiDefs.MAX_MIDI);
            }

            _clclMout.Send(e);
        }

        /// <summary>
        /// Clean up.
        /// </summary>
        /// <param name="e"></param>
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            SaveSettings();
            base.OnFormClosing(e);
        }

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            // Wait a bit in case there are some lingering events.
            System.Threading.Thread.Sleep(100);

            if (disposing)
            {
                // Dispose our stuff.
                MM.Dispose();
                components?.Dispose();
                components = null;
            }

            base.Dispose(disposing);
        }
        #endregion

        #region User settings
        /// <summary>
        /// Edit the options in a property grid.
        /// </summary>
        void Settings_Click(object? sender, EventArgs e)
        {
            // Make ordered list of patch names.
            //Dictionary<int, string> vals = [];
            //Enumerable.Range(0, MidiDefs.MAX_MIDI + 1).ForEach(i => vals.Add(i, MidiDefs.Instruments.GetName(i) ?? "UNKNOWN"));


            var changes = SettingsEditor.Edit(_settings, "User Settings", 300);

            // Detect changes of interest.
            bool restart = changes.Any(ch => ch.name == "DrawColor" || ch.name == "OutputDevice");

            if (restart)
            {
                MessageBox.Show("Restart required for device changes to take effect");
            }

            SaveSettings();
        }

        /// <summary>
        /// Collect and save user settings.
        /// </summary>
        void SaveSettings()
        {
            _settings.FormGeometry = new Rectangle(Location, Size);
            _settings.Save();
        }
        #endregion

        #region Event handlers
        /// <summary>
        /// Something arrived from a midi device.
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        void Mgr_MessageReceived(object? sender, BaseEvent e)
        {
            _logger.Debug($"Midi Received [{e}]");
        }

        /// <summary>
        /// Something sent to a midi device.
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        void Mgr_MessageSent(object? sender, BaseEvent e)
        {
            _logger.Debug($"Midi Sent [{e}]");
        }
        #endregion

        #region Event handlers
        /// <summary>
        /// Show log events.
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        void LogManager_LogMessage(object? sender, LogMessageEventArgs e)
        {
            this.InvokeIfRequired(_ => { tvInfo.Append($"{e.Message}"); });
        }
        #endregion
    }
}
