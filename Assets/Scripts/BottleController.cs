using UnityEngine;
using System.Collections.Generic;

public class TestTubeController : MonoBehaviour
{
    [Header("Motion Settings")]
    public float tiltAngle = 90f;
    public float rotateSpeed = 2f;

    [Header("Texture Scale Settings")]
    public float targetTextureScale = 0.8f; // Scale khi nghiêng tối đa
    // Scale gốc sẽ được lấy tự động lúc Start

    [Header("Color Levels Configuration")]
    public List<LiquidLevel> colorLevels;

    [Header("Pouring Logic")]
    [Range(0f, 1f)] public float thresholdFull = 0.8f;
    [Range(0f, 1f)] public float thresholdEmpty = 1f;
    public float basePourRate = 0.5f;
    public float tiltAcceleration = 1f;

    [Header("Debug Info")]
    [SerializeField] private float currentFill;
    [SerializeField] private Color currentTopColorDebug;

    private Material tubeMaterial;
    private float originalTextureScale;
    private Quaternion originalRotation;
    private bool isPouring = false; // Biến này dùng cho việc tự click chuột để đổ

    // Shader IDs
    private int fillAmountID;
    private int scaleID;
    private int color1ID, color2ID, color3ID, color4ID;

    [Header("Components")]
    public Transform leftLipPoint;  // Kéo object LeftLip vào đây
    public Transform rightLipPoint;

    public Transform liquidBottomPoint; // Kéo object đáy vào đây (ứng với -0.6)
    public Transform liquidTopPoint;
    // Component LineRenderer trên chính object này sẽ tự động được lấy
    private LineRenderer streamLineRenderer;


    public GameObject bottleCap;

    public AudioClip completeSound;  
    private AudioSource audioSource;

    [System.Serializable]
    public struct LiquidLevel
    {
        public string name;
        public Color color;
        public float maxFill;
    }

    void Awake()
    {
        SpriteRenderer sr = GetComponent<SpriteRenderer>();

        if (sr != null)
        {
            tubeMaterial = sr.material;
        }
        else
        {
            Debug.LogError("Thiếu SpriteRenderer trên " + gameObject.name);
            return;
        }

        // Khởi tạo ID Shader
        fillAmountID = Shader.PropertyToID("_FillAmount");
        scaleID = Shader.PropertyToID("_Scale");
        color1ID = Shader.PropertyToID("_Color01");
        color2ID = Shader.PropertyToID("_Color02");
        color3ID = Shader.PropertyToID("_Color03");
        color4ID = Shader.PropertyToID("_Color04");

        originalRotation = transform.rotation;

        // Lấy mức nước hiện tại
        currentFill = tubeMaterial.GetFloat(fillAmountID);
        streamLineRenderer = GetComponent<LineRenderer>();
        if (streamLineRenderer == null)
        {
            Debug.LogWarning("Chưa thêm LineRenderer vào bình " + gameObject.name);
        }
        // Đảm bảo tắt lúc đầu
        if (streamLineRenderer != null) streamLineRenderer.enabled = false;
        // Lấy Scale gốc quan trọng
        if (tubeMaterial.HasProperty(scaleID))
        {
            originalTextureScale = tubeMaterial.GetFloat(scaleID);
        }

    }
    void Start()
    {
        // Mặc định khi game bắt đầu thì ẩn nắp đi
        if (bottleCap != null)
        {
            bottleCap.SetActive(false);
        }
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
        }

    }
    public void InitializeTubesManually()
    {
        UpdateShaderColors();
        SetFillAmountDirectly(currentFill);
    }

    void Update()
    {
        // 1. QUAN TRỌNG: Luôn cập nhật Scale texture dựa trên độ nghiêng thực tế
        // Hàm này sẽ hoạt động cho cả PouringManager lẫn Manual Control
        UpdateTextureScale();

        // 2. Logic tự xoay (Manual) - Chỉ bật nếu bạn muốn tự test bằng chuột
        // HandleRotation(); 
        // UpdateManualPouringPhysics();

        // 3. Debug màu
        currentTopColorDebug = GetTopColor();
    }

    private void OnMouseDown() => isPouring = true;
    private void OnMouseUp() => isPouring = false;

    // --- LOGIC SCALE TEXTURE (ĐÃ TÍCH HỢP LẠI) ---
    void UpdateTextureScale()
    {
        if (tubeMaterial == null) return;

        // Tính góc nghiêng hiện tại so với góc gốc
        float currentAngle = Quaternion.Angle(transform.rotation, originalRotation);

        // Tính tỷ lệ nghiêng (0 là đứng thẳng, 1 là nghiêng tối đa theo tiltAngle)
        float tiltProgress = Mathf.Clamp01(currentAngle / Mathf.Abs(tiltAngle));

        // Lerp giữa Scale gốc và Scale mục tiêu
        float currentTextureScale = Mathf.Lerp(originalTextureScale, targetTextureScale, tiltProgress);

        // Đẩy giá trị vào Shader
        tubeMaterial.SetFloat(scaleID, currentTextureScale);
    }

   

    public Color GetTopColor()
    {
        if (currentFill <= -0.6f + 0.005f) return Color.clear;

        for (int i = colorLevels.Count - 1; i >= 0; i--)
        {
            float lowerLimit = (i == 0) ? -0.6f : colorLevels[i - 1].maxFill;
            if (currentFill > lowerLimit + 0.001f) return colorLevels[i].color;
        }
        return Color.clear;
    }

    public bool CanPourInto(Color incomingColor)
    {
        if (currentFill >= colorLevels[colorLevels.Count - 1].maxFill - 0.01f) return false;
        if (currentFill <= -0.6f + 0.01f) return true;
        Color myTopColor = GetTopColor();
        return IsColorSame(myTopColor, incomingColor);
    }

    private bool IsColorSame(Color a, Color b)
    {
        return Mathf.Abs(a.r - b.r) < 0.05f && Mathf.Abs(a.g - b.g) < 0.05f && Mathf.Abs(a.b - b.b) < 0.05f;
    }

    public bool IsBottleComplete()
    {
        if (currentFill <= -0.6f + 0.01f) return false;
        float maxPossibleFill = colorLevels[colorLevels.Count - 1].maxFill;
        if (currentFill < maxPossibleFill - 0.01f) return false;

        if (colorLevels.Count < 4) return false;

        Color baseColor = colorLevels[0].color;
        foreach (var level in colorLevels)
        {
            // Nếu có bất kỳ tầng nào khác màu đáy -> Chưa hoàn thành
            if (!IsColorSame(level.color, baseColor)) return false;
        }
        return true;
    }

    public int GetCurrentLevelIndex()
    {
        if (currentFill <= -0.6f + 0.01f) return -1;
        for (int i = 0; i < colorLevels.Count; i++)
        {
            if (currentFill <= colorLevels[i].maxFill + 0.005f) return i;
        }
        return colorLevels.Count - 1;
    }

    public void SetLevelColor(int index, Color newColor)
    {
        if (index < 0 || index >= colorLevels.Count) return;

        var level = colorLevels[index];
        level.color = newColor;
        colorLevels[index] = level;

        string propertyName = "_Color0" + (index + 1);
        tubeMaterial.SetColor(propertyName, newColor);
    }

    public void UpdateShaderColors()
    {
        if (tubeMaterial == null || colorLevels == null || colorLevels.Count == 0) return;
        if (colorLevels.Count >= 1) tubeMaterial.SetColor(color1ID, colorLevels[0].color);
        if (colorLevels.Count >= 2) tubeMaterial.SetColor(color2ID, colorLevels[1].color);
        if (colorLevels.Count >= 3) tubeMaterial.SetColor(color3ID, colorLevels[2].color);
        if (colorLevels.Count >= 4) tubeMaterial.SetColor(color4ID, colorLevels[3].color);
    }
    public Vector3 GetPourPoint(float direction)
    {
        if (direction > 0)
            return leftLipPoint != null ? leftLipPoint.position : transform.position;
        else
            return rightLipPoint != null ? rightLipPoint.position : transform.position;
    }

    // 2. Lấy điểm trung tâm miệng bình (Dùng để làm đích đến cho nước chảy vào)
    public Vector3 GetMouthCenter()
    {
        if (leftLipPoint != null && rightLipPoint != null)
        {
            return (leftLipPoint.position + rightLipPoint.position) / 2f;
        }
        return transform.position;
    }

 
    // Thêm tham số 'direction' để biết vẽ từ mép nào
    public void SetStreamState(bool active, float direction, Color streamColor = default, float downwardEndY = -10f)
    {
        if (streamLineRenderer == null) return;

        streamLineRenderer.enabled = active;

        if (active)
        {
            streamLineRenderer.startColor = streamColor;
            streamLineRenderer.endColor = streamColor;

            // Lấy vị trí bắt đầu từ đúng cái mép đang nghiêng
            Vector3 startPos = GetPourPoint(direction);

            // Điểm cuối thẳng đứng xuống dưới
            Vector3 endPos = new Vector3(startPos.x, downwardEndY, startPos.z);

            streamLineRenderer.SetPosition(0, startPos);
            streamLineRenderer.SetPosition(1, endPos);
        }
    }
    public float GetWaterSurfaceY(float currentFillAmount)
    {
        if (liquidBottomPoint == null || liquidTopPoint == null)
        {
            // Fallback nếu bạn quên gán biến: trả về vị trí đáy bình mặc định
            return transform.position.y - 1.5f;
        }

        // 1. Xác định phạm vi FillAmount trong Shader
        float minShaderFill = -0.6f;
        float maxShaderFill = 0.37f; // Giá trị max của tầng 4

        // 2. Tính tỷ lệ phần trăm (0.0 đến 1.0) của mức nước hiện tại
        // Ví dụ: Nếu current là -0.6 -> t = 0. Nếu current là 0.37 -> t = 1.
        float t = Mathf.InverseLerp(minShaderFill, maxShaderFill, currentFillAmount);

        // 3. Nội suy vị trí Y trong không gian thực tế dựa trên tỷ lệ t
        float sy = Mathf.Lerp(liquidBottomPoint.position.y, liquidTopPoint.position.y, t) - 0.08f;
        return sy;
    }
    public float GetMaxFillOfLevel(int levelIndex)
    {
        if (levelIndex < 0) return -0.6f;
        if (levelIndex >= colorLevels.Count) return colorLevels[colorLevels.Count - 1].maxFill;
        return colorLevels[levelIndex].maxFill;
    }

    public void SetFillAmountDirectly(float amount)
    {
        currentFill = amount;
        tubeMaterial.SetFloat(fillAmountID, currentFill);
    }
    public bool IsUniformColor()
    {
        if (colorLevels.Count == 0) return false;

        Color baseColor = colorLevels[0].color;
        foreach (var level in colorLevels)
        {
            if (!IsColorSame(level.color, baseColor)) return false;
        }
        // Nếu tất cả các tầng đều cùng màu -> Trả về true
        return true;
    }

    public void LockBottle()
    {
        // 1. Hiện cái nắp
        if (bottleCap != null)
        {
            bottleCap.SetActive(true);
        }

        if (completeSound != null && audioSource != null)
        {
            // PlayOneShot giúp âm thanh không bị ngắt quãng nếu có âm thanh khác chen ngang
            audioSource.PlayOneShot(completeSound);
        }
    }
    // --- (OPTIONAL) HÀM TỰ XOAY MANUAL ---
    // Chỉ dùng nếu bạn muốn test bằng cách giữ chuột kéo bình
    /*void HandleRotation()
    {
        Quaternion targetRot = isPouring ? Quaternion.Euler(0, 0, tiltAngle) : originalRotation;
        transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * rotateSpeed);
    }

    void UpdateManualPouringPhysics()
    {
        if (!isPouring) return; // Chỉ chạy khi đang giữ chuột

        float currentAngle = Quaternion.Angle(transform.rotation, originalRotation);
        float tiltProgress = Mathf.Clamp01(currentAngle / Mathf.Abs(tiltAngle));
        float absMin = -0.6f;
        float absMax = colorLevels[colorLevels.Count - 1].maxFill;
        float liquidRatio = Mathf.InverseLerp(absMin, absMax, currentFill);
        float currentThreshold = Mathf.Lerp(thresholdEmpty, thresholdFull, liquidRatio);

        if (tiltProgress >= currentThreshold)
        {
            float excessTilt = Mathf.InverseLerp(currentThreshold, 1.0f, tiltProgress);
            float speed = basePourRate + (excessTilt * tiltAcceleration);
            currentFill = Mathf.MoveTowards(currentFill, absMin, Time.deltaTime * speed);
            tubeMaterial.SetFloat(fillAmountID, currentFill);
        }
    }*/
}