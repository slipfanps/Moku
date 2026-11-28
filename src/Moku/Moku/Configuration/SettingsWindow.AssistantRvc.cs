using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Moku.Localization;
using Moku.Services;
using Moku.Services.Assistant;

namespace Moku.Configuration;

/// <summary>
/// Settings → Assistant → «Свои голоса (RVC)»: the user's own RVC models from the voices folder, for personal use.
/// Picking one runs the safe check in the background; a model that fails it shows the per-file toggle to load it
/// without the check. Moku downloads no models; conversion runs in the user's Applio.
/// </summary>
internal static partial class SettingsWindow
{
	private static Action? _assistantRvcRefresh;

	private static bool _assistantRvcHooked;

	private static readonly HashSet<string> _assistantRvcChecking = new HashSet<string>(StringComparer.Ordinal);

	private static UIElement[] AssistantRvcRows(Func<AssistantSettings> now, Action<Func<AssistantSettings, AssistantSettings>> track)
	{
		Grid? modelRow = null;
		Grid? unsafeRow = null;
		Grid? applioRow = null;
		Grid? useRow = null;
		List<(string, string)> Options()
		{
			List<(string, string)> list = new List<(string, string)> { ("", Loc.T("Off")) };
			list.AddRange(RvcVoices.Scan().Select((RvcModel m) => (m.Id, m.Name)));
			return list;
		}
		void StartCheck(RvcModel model)
		{
			lock (_assistantRvcChecking)
			{
				if (!_assistantRvcChecking.Add(model.Id))
				{
					return;
				}
			}
			AssistantSettings settings = now();
			Task.Run(delegate
			{
				try
				{
					RvcHelper.Shared.Check(model, settings, CancellationToken.None);
				}
				catch (Exception ex)
				{
					Log.Write("Assistant: RVC check of " + model.Name + " failed: " + ex.Message);
					RvcVoices.Remember(model, new RvcCheck(Safe: true, Usable: false, ex.Message));
				}
				finally
				{
					lock (_assistantRvcChecking)
					{
						_assistantRvcChecking.Remove(model.Id);
					}
					_assistantRvcRefresh?.Invoke();
				}
			});
		}
		void Refresh()
		{
			AssistantSettings assistantSettings = now();
			RvcModel? rvcModel = RvcVoices.Find(assistantSettings.RvcVoice);
			(string Folder, string Python)? tuple = RvcVoices.FindApplio(assistantSettings.RvcApplio);
			string text = Loc.T("Personal use only: use voices you have the rights to (your own, or with the speaker's consent).");
			RvcCheck? rvcCheck = (((object)rvcModel != null) ? RvcVoices.CheckOf(rvcModel) : null);
			if ((object)rvcModel != null)
			{
				bool flag;
				lock (_assistantRvcChecking)
				{
					flag = _assistantRvcChecking.Contains(rvcModel.Id);
				}
				string text2 = ((!tuple.HasValue) ? Loc.T("Choose the Applio folder below to convert the voice.") :(flag ? Loc.T("Checking the model…") : (((object)rvcCheck == null) ? "" : ((!rvcCheck.Safe) ? Loc.T("The model does not load in safe mode.") : ((!rvcCheck.Usable) ? Loc.T("Not usable: {0}", rvcCheck.Detail) : Loc.T("Loads in safe mode: {0}.", rvcCheck.Detail))))));
				text = ((text2.Length > 0) ? (text2 + " " + text) : text);
				if ((object)rvcCheck == null && !flag && tuple.HasValue)
				{
					StartCheck(rvcModel);
				}
			}
			if (modelRow != null)
			{
				SetRowNote(modelRow, text);
			}
			if (unsafeRow != null)
			{
				unsafeRow.Visibility = ((!((object)rvcModel != null && (object)rvcCheck != null && !rvcCheck.Safe)) ? Visibility.Collapsed : Visibility.Visible);
			}
			string? text3 = ((assistantSettings.RvcApplio.Length == 0) ? RvcVoices.SuggestApplio() : null);
			if (applioRow != null)
			{
				SetRowNote(applioRow, tuple.HasValue ? Loc.T("Uses {0} with its own Python; Moku installs nothing there.", tuple.Value.Folder) : ((assistantSettings.RvcApplio.Length > 0) ? Loc.T("This folder has no Applio with its Python.") : ((text3 != null) ? Loc.T("Not chosen. Applio found at {0}.", text3) : Loc.T("Not chosen. Install Applio and enter its folder."))));
			}
			if (useRow != null)
			{
				useRow.Visibility = ((text3 == null) ? Visibility.Collapsed : Visibility.Visible);
			}
		}
		AssistantSettings a = now();
		modelRow = SelectRow("Own voice", "An RVC model from your voices folder.", Options(), a.RvcVoice, delegate(string key)
		{
			track((AssistantSettings x) => x with
			{
				RvcVoice = key
			});
			Refresh();
		});
		Grid grid = RowShell("Voices folder", RvcVoices.Root, new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Children =
			{
				(UIElement)SmallButton("Open voices folder", delegate
				{
					try
					{
						Directory.CreateDirectory(RvcVoices.Root);
						Process.Start(new ProcessStartInfo("explorer.exe", "\"" + RvcVoices.Root + "\"")
						{
							UseShellExecute = true
						});
					}
					catch (Exception ex)
					{
						Log.Write("Assistant: could not open the voices folder: " + ex.Message);
					}
				}),
				(UIElement)WithLeftGap(SmallButton("Refresh", delegate
				{
					ComboBox? comboBox = ((modelRow != null) ? FindChild<ComboBox>(modelRow) : null);
					if (comboBox != null)
					{
						SetPopUpOptions(comboBox, Options(), now().RvcVoice);
					}
					Refresh();
				}), 8.0)
			}
		});
		unsafeRow = Row("Load without the check (may run code)", "A .pth can run code: only for a file you trust.", (object)RvcVoices.Find(a.RvcVoice) != null && RvcVoices.Allowed(a, RvcVoices.Find(a.RvcVoice)!), delegate(bool on)
		{
			RvcModel? rvcModel2 = RvcVoices.Find(now().RvcVoice);
			if ((object)rvcModel2 == null)
			{
				return false;
			}
			string hash = RvcVoices.Sha256(rvcModel2.PthPath);
			track((AssistantSettings x) => x with
			{
				RvcUnsafe = string.Join(";", (from h in x.RvcUnsafe.Split(';', StringSplitOptions.RemoveEmptyEntries)
					where h != hash
					select h).Concat(on ? new string[1] { hash } : Array.Empty<string>()))
			});
			return on;
		});
		Grid grid2 = SliderRow("Pitch shift (semitones)", "+12: a male voice into a female model, −12 the other way.", a.RvcPitch, -12, 12, delegate(int v)
		{
			track((AssistantSettings x) => x with
			{
				RvcPitch = v
			});
		});
		Grid grid3 = ChoiceRow("Convert on", "On the processor a sentence takes 10–20 s.", new(string, string)[2]
		{
			("auto", "Graphics card"),
			("cpu", "Processor")
		}, a.RvcDevice, delegate(string key)
		{
			track((AssistantSettings x) => x with
			{
				RvcDevice = key
			});
		});
		applioRow = TextRow("Applio folder", "", a.RvcApplio, delegate(string text)
		{
			track((AssistantSettings x) => x with
			{
				RvcApplio = text.Trim()
			});
			Refresh();
		}, 260.0);
		useRow = RowShell("Use the Applio found on this PC", "Its Python is used as it is; nothing is installed.", SmallButton("Use this folder", delegate
		{
			string? folder = RvcVoices.SuggestApplio();
			if (folder != null)
			{
				track((AssistantSettings x) => x with
				{
					RvcApplio = folder
				});
				TextBox? textBox = ((applioRow != null) ? FindChild<TextBox>(applioRow) : null);
				if (textBox != null)
				{
					textBox.Text = folder;
				}
				Refresh();
			}
		}));
		_assistantRvcRefresh = delegate
		{
			System.Windows.Application.Current?.Dispatcher.BeginInvoke(DispatcherPriority.Background, (Action)Refresh);
		};
		if (!_assistantRvcHooked)
		{
			_assistantRvcHooked = true;
			RvcVoices.CheckChanged += delegate
			{
				_assistantRvcRefresh?.Invoke();
			};
		}
		Refresh();
		return new UIElement[7] { modelRow, grid, unsafeRow, grid2, grid3, applioRow, useRow };
	}
}
