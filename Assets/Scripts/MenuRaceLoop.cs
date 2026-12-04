using UnityEngine;

[RequireComponent(typeof(Camera))]
public class MenuRaceLoop : MonoBehaviour
{
    [SerializeField] Transform leftCar, rightCar;
    [SerializeField] Material asphalt, lanePaint, barrier, wallArrows, grass;
    [SerializeField] GameObject pineTree;
    [SerializeField] Material blueBlock, yellowBlock;
    const float BlockSize = 1f;
    readonly Transform[] sections = new Transform[12];
    readonly GameObject[] blocks = new GameObject[12];
    const float CarDepth = 8f;
    const float SectionLength = 16f;
    const float Cycle = 8f;
    static readonly Vector3 Origin = new Vector3(-500f, 0f, 0f);
    float elapsed;
    AudioSource menuMusic;
    AudioSource selectionMusic;

    void Start()
    {
        menuMusic = CreateMusicSource("MenuSoundtrack");
        selectionMusic = CreateMusicSource("VehicleSelectionSoundtrack");
        menuMusic.Play();

        transform.position = Origin + new Vector3(6, 5, -11);
        transform.LookAt(Origin + new Vector3(-1.5f, 1, 1));
        Camera camera = GetComponent<Camera>();
        camera.fieldOfView = 40;
        camera.farClipPlane = 145;

        Transform stage = new GameObject("Menu racetrack").transform;
        stage.position = Origin;
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(stage.gameObject, gameObject.scene);
        Piece(stage, "Infield", new Vector3(0,-.55f,60), new Vector3(280,1,200), grass);
        for (int i = 0; i < sections.Length; i++)
        {
            Transform section = new GameObject("Track section").transform;
            section.SetParent(stage, false);
            sections[i] = section;
            Piece(section, "Asphalt", new Vector3(0,-.15f,0), new Vector3(10,.3f,SectionLength), asphalt);
            if (i % 3 == 0)
            {
                bool leftLane = i % 6 == 0;
                blocks[i] = Piece(section, "Color block", new Vector3(leftLane ? -2 : 2, 1, 0),
                    Vector3.one * BlockSize, leftLane ? yellowBlock : blueBlock);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                Piece(section, "Barrier", new Vector3(side * 5.3f,.35f,0), new Vector3(.6f,1.3f,SectionLength), barrier);
                GameObject arrows = GameObject.CreatePrimitive(PrimitiveType.Quad);
                arrows.name = "Wall arrows";
                arrows.transform.SetParent(section, false);
                arrows.transform.localPosition = new Vector3(side * 4.99f, .5f, 0);
                arrows.transform.localRotation = Quaternion.Euler(0, side * 90f, 0);
                arrows.transform.localScale = new Vector3(SectionLength, .96f, 1);
                Renderer panel = arrows.GetComponent<Renderer>();
                panel.sharedMaterial = wallArrows;
                if (side < 0)
                {
                    var properties = new MaterialPropertyBlock();
                    properties.SetVector("_BaseMap_ST", new Vector4(-1, 1, 1, 0));
                    panel.SetPropertyBlock(properties);
                }
                Destroy(arrows.GetComponent<Collider>());
                Instantiate(pineTree, section).transform.localPosition = new Vector3(side * 12,0,side * 4);
                Piece(section, "Lane dash", new Vector3(0,.01f,side * 4), new Vector3(.12f,.02f,3), lanePaint);
            }
        }
        ApplySelectedCar.MatchRimsToBody(leftCar);
        ApplySelectedCar.MatchRimsToBody(rightCar);
        Pose();
    }

    AudioSource CreateMusicSource(string resource)
    {
        AudioSource source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.clip = Resources.Load<AudioClip>(resource);
        source.loop = true;
        source.spatialBlend = 0f;
        source.volume = .36f;
        return source;
    }

    internal void SetVehicleSelectionMusic(bool selecting)
    {
        if (selectionMusic == null || selectionMusic.clip == null) return;

        if (selecting && !selectionMusic.isPlaying)
        {
            menuMusic.Pause();
            selectionMusic.Play();
        }
        else if (!selecting && selectionMusic.isPlaying)
        {
            selectionMusic.Stop();
            menuMusic.UnPause();
        }
    }

    static GameObject Piece(Transform parent, string label, Vector3 position, Vector3 size, Material material)
    {
        GameObject piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
        piece.name = label;
        piece.transform.SetParent(parent, false);
        piece.transform.localPosition = position;
        piece.transform.localScale = size;
        piece.GetComponent<MeshRenderer>().sharedMaterial = material;
        Destroy(piece.GetComponent<BoxCollider>());
        return piece;
    }

    void Update()
    {
        elapsed = Mathf.Repeat(elapsed + Time.unscaledDeltaTime, Cycle);
        Pose();
    }

    void Pose()
    {
        float lead = 1.3f * Mathf.Cos(elapsed * 2 * Mathf.PI / Cycle);
        float distance = elapsed * 24f;
        for (int i = 0; i < sections.Length; i++)
        {
            float z = Mathf.Repeat(i * SectionLength + distance, SectionLength * sections.Length);
            float sectionDepth = z - 24f;
            sections[i].localPosition = Vector3.forward * sectionDepth;
            if (blocks[i] != null)
            {
                float carFront = CarDepth + (i % 6 == 0 ? -lead : lead) - 1.8f;
                Transform block = blocks[i].transform;
                float phase = elapsed * 2 * Mathf.PI / Cycle;
                Vector3 position = block.localPosition;
                position.y = BlockSize / 2 + .25f + .12f * Mathf.Sin(phase * 3 + i);
                block.localPosition = position;
                block.localRotation = Quaternion.Euler(0, 45 + elapsed * 45, 0);
                blocks[i].SetActive(sectionDepth < carFront);
            }
        }
        leftCar.position = Origin + new Vector3(-2,.32f,CarDepth - lead);
        rightCar.position = Origin + new Vector3(2,.32f,CarDepth + lead);
    }
}
