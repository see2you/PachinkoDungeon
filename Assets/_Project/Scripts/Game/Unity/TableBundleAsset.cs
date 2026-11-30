using System;
using System.Collections.Generic;
using PD.Data;
using UnityEngine;

namespace PD.Game
{
    /// <summary>
    /// 앱에 넣는 표 (<c>Assets/_Project/Data/*.json</c>)와 그 목록(<c>Config/tables_manifest.json</c>), 원격 표의 설정(<c>Config/remote_tables.json</c>).
    /// 에디터 메뉴 <c>PD/Build Scenes</c>가 <c>Assets/_Project/Config/TableBundle.asset</c>으로 만들고 채운다 (표를 더하거나 빼면 다시 누른다).
    /// Boot 장면이 이것으로 <see cref="TableBundle"/>을 만든다. 표는 Addressables에 넣지 않는다 (U3 총괄 전달: 원격 표는 PD.Data가 따로 받는다).
    /// </summary>
    public sealed class TableBundleAsset : ScriptableObject
    {
        [SerializeField] TextAsset manifest;
        [SerializeField] TextAsset remoteConfig;
        [SerializeField] List<TextAsset> tables = new List<TextAsset>();

        /// <summary>표의 수.</summary>
        public int Count
        {
            get { return tables.Count; }
        }

        /// <summary>에디터 메뉴가 채운다.</summary>
        public void Set(TextAsset manifestFile, TextAsset remoteConfigFile, List<TextAsset> tableFiles)
        {
            manifest = manifestFile;
            remoteConfig = remoteConfigFile;
            tables = new List<TextAsset>(tableFiles);
        }

        /// <summary>앱의 표 묶음 (표 이름 = 파일 이름). 목록과 표가 어긋나면 멈춘다.</summary>
        public TableBundle ToBundle()
        {
            if (manifest == null) throw new InvalidOperationException("표 목록(tables_manifest.json)이 없다. 메뉴 PD/Build Scenes를 다시 누른다.");
            var texts = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (TextAsset t in tables)
            {
                if (t == null) throw new InvalidOperationException("표 묶음에 빈 칸이 있다. 메뉴 PD/Build Scenes를 다시 누른다.");
                texts[t.name] = t.text;
            }
            return new TableBundle(TableManifest.Parse(manifest.text), texts);
        }

        /// <summary>원격 표의 설정 (파일이 없으면 쓰지 않음).</summary>
        public RemoteTableConfig Remote()
        {
            return remoteConfig != null ? RemoteTableConfig.Parse(remoteConfig.text) : new RemoteTableConfig();
        }
    }
}
