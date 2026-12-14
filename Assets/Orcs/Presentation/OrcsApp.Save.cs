using System;
using System.IO;
using CoolestOrc.Storage;
using UnityEngine;

namespace CoolestOrc.Presentation
{
    public sealed partial class OrcsApp
    {
        private string loadNotice;

        private void RestoreMatch()
        {
            saveStore = new MatchSaveStore(Path.Combine(Application.persistentDataPath, "offline-match.orcs"));
            try
            {
                LoadedMatch saved = saveStore.Load();
                if (saved == null) return;
                session = saved.Session; useBots = saved.UseBots; playerCount = session.View.Players.Count;
                session.Changed += OnMatchChanged;
                savedVersion = saved.RecoveredBackup ? -1 : session.View.Version;
                if (saved.RecoveredBackup)
                    loadNotice = UiText.T("Последнее сохранение повреждено. Восстановлена предыдущая копия; последний ход мог не сохраниться.",
                        "The latest save was damaged. The previous copy was restored; the last move may be missing.");
            }
            catch (Exception error)
            {
                if (!MatchSaveStore.ExpectedFailure(error)) throw;
                Debug.LogWarning("Could not restore the offline match: " + error.Message);
                loadNotice = UiText.T("Сохранённую партию не удалось прочитать. Можно начать новую игру.", "The saved match could not be read. You can start a new game.");
            }
        }

        private void SaveMatch()
        {
            if (saveStore == null || session == null || savedVersion == session.View.Version) return;
            try
            {
                saveStore.Save(session, useBots); savedVersion = session.View.Version; saveFailed = false;
            }
            catch (Exception error)
            {
                if (!MatchSaveStore.ExpectedFailure(error)) throw;
                if (!saveFailed) Debug.LogWarning("Could not save the offline match: " + error.Message);
                saveFailed = true;
            }
        }
    }
}
