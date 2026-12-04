using System;
using System.ComponentModel.DataAnnotations;
using System.IO;
using System.Threading.Tasks;

namespace SourceGit.ViewModels
{
    public class Archive : Popup
    {
        [Required(ErrorMessage = "Output file name is required")]
        public string SaveFile
        {
            get => _saveFile;
            set
            {
                if (SetProperty(ref _saveFile, value, true))
                {
#if ANDROID
                    _destination = null;
#endif
                }
            }
        }

        public object BasedOn
        {
            get;
            private set;
        }

        public Archive(Repository repo, Models.Branch branch)
        {
            _repo = repo;
            _revision = branch.Head;
            _saveFile = $"archive-{Path.GetFileName(branch.Name)}.zip";
            BasedOn = branch;
        }

        public Archive(Repository repo, Models.Commit commit)
        {
            _repo = repo;
            _revision = commit.SHA;
            _saveFile = $"archive-{commit.SHA.AsSpan(0, 10)}.zip";
            BasedOn = commit;
        }

        public Archive(Repository repo, Models.Tag tag)
        {
            _repo = repo;
            _revision = tag.SHA;
            _saveFile = $"archive-{Path.GetFileName(tag.Name)}.zip";
            BasedOn = tag;
        }

#if ANDROID
        public void SetDestination(Avalonia.Platform.Storage.IStorageFile file)
        {
            SaveFile = file.Name;
            _destination = file;
        }

        private Avalonia.Platform.Storage.IStorageFile _destination;
#endif

        public override async Task<bool> Sure()
        {
            using var lockWatcher = _repo.LockWatcher();
            ProgressDescription = "Archiving ...";

            var log = _repo.CreateLog("Archive");
            Use(log);

            var path = _saveFile;
#if ANDROID
            var destination = _destination;
            if (destination != null)
                path = Path.Combine(Native.OS.BasicDirectories.CacheDir, $"archive-{Guid.NewGuid():N}.zip");
#endif

            bool succ;
            try
            {
                succ = await new Commands.Archive(_repo.FullPath, _revision, path)
                    .Use(log)
                    .ExecAsync();
#if ANDROID
                if (succ && destination != null)
                {
                    await using var input = File.OpenRead(path);
                    await using var output = await destination.OpenWriteAsync();
                    await input.CopyToAsync(output);
                }
#endif
            }
            catch (Exception ex)
            {
                _repo.SendNotification(ex.Message, true);
                succ = false;
            }
            finally
            {
#if ANDROID
                if (destination != null)
                    File.Delete(path);
#endif
                log.Complete();
            }

            if (succ)
                _repo.SendNotification($"Save archive to : {_saveFile}");
            return succ;
        }

        private readonly Repository _repo = null;
        private string _saveFile;
        private readonly string _revision;
    }
}
