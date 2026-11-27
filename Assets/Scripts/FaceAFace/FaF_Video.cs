using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Video;

public struct VideoInfo
{
    public string url;
    public Sprite answer;
    public List<int> timestamps;

    public String toString() { return "videoURL:" + url; }

    static public VideoInfo init(RawDataVideo rawData, string folder = "")
    {
        VideoInfo video = new()
        {
            url = Path.Combine(folder, rawData.file)
        };

        Texture2D texture = new(1, 1);
        texture.LoadImage(System.IO.File.ReadAllBytes(Path.Combine(folder, rawData.answerImage)));
        video.answer = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f));

        video.timestamps = new List<int>();
        foreach (string timestamp in rawData.timeStamps)
        {
            string[] timeComponents = timestamp.Split(':');
            int seconds = int.Parse(timeComponents[0]) * 60 + int.Parse(timeComponents[1]);
            video.timestamps.Add(seconds);
        }

        return video;
    }
}

[Serializable]
public class RawDataVideo
{
    public string file;
    public string answerImage;
    public List<string> timeStamps;
}
[Serializable]
public class RawDataVideos
{
    public RawDataVideo[] rawDataVideos;
}

public class FaF_Video : FaceAFace
{
    [Header("---------- Face à Face - Video ---------")]
    [SerializeField] private InputActionReference nextAction;

    [SerializeField] private VideoPlayer videoPlayer;
    [SerializeField] private RawImage videoImage;
    [SerializeField] private Image answerImage;

    [Header("Other")]
    [SerializeField] private Sprite finalImage;
    [SerializeField] protected Button showAnswerButton;
    [SerializeField] protected Button returnMenuButton;

    private List<VideoInfo> videos;
    protected int currentVideoIndex;
    private Vector2 answerImageBaseSize;

    private void Awake()
    {
        videoPlayer.renderMode = VideoRenderMode.APIOnly;
        answerImageBaseSize = answerImage.rectTransform.rect.size;
    }

    static string VideoFolderPath => Path.Combine(Application.persistentDataPath, "videos");

    #region Enable/Disable
    public override void OnEnable()
    {
        base.OnEnable();
        nextAction.action.started += next;
        videoPlayer.prepareCompleted += OnVideoPrepared;
    }
    public override void OnDisable()
    {
        base.OnDisable();
        nextAction.action.started -= next;
        videoPlayer.prepareCompleted += OnVideoPrepared;
    }

    // Manage Actions
    public override void enableActions()
    {
        base.enableActions();
        if (!(answerState || chooseState))
        {
            videoPlayer.Play();
        }
    }
    public override void disableActions()
    {
        base.disableActions();
        videoPlayer.Pause();
    }
    #endregion Enable/Disable

    #region Initialize
    public override void Start()
    {
        returnMenuButton.gameObject.SetActive(false);

        // Lecture des vidéos à ajouter
        RawDataVideos rawDataVideos = JsonUtility.FromJson<RawDataVideos>(File.ReadAllText(Path.Combine(VideoFolderPath, "videos.json")));

        // Initialisation des listes
        videos = new List<VideoInfo>();

        // Disable button
        showAnswerButton.gameObject.SetActive(false);

        foreach (RawDataVideo rawDataVideo in rawDataVideos.rawDataVideos)
        {
            videos.Add(VideoInfo.init(rawDataVideo, VideoFolderPath));
        }

        base.Start();
    }
    #endregion Initialize

    public override void resetGame()
    {
        // Reset image Sprite
        videoImage.gameObject.SetActive(true);
        answerImage.gameObject.SetActive(false);

        setVideo();
        base.resetGame();
    }

    public void setVideo()
    {
        VideoInfo currentVideo = videos[currentVideoIndex];
        answerImage.sprite = currentVideo.answer;
        videoPlayer.url = currentVideo.url;
        videoPlayer.Prepare();
        videoPlayer.Pause();
    }

    private void OnVideoPrepared(VideoPlayer preparedVideo)
    {
        videoPlayer.Pause();

        videoImage.texture = preparedVideo.texture;
        videoImage.color = Color.white;

        gameDuration = (float)preparedVideo.length;
        VideoInfo currentVideo = videos[currentVideoIndex]; 
        pointTimeFraction = new()
        {
            currentVideo.timestamps.Count > 0 ? (gameDuration - currentVideo.timestamps[2]) / gameDuration : 0.25f,
            currentVideo.timestamps.Count > 0 ? (currentVideo.timestamps[2] - currentVideo.timestamps[1]) / gameDuration : 0.25f,
            currentVideo.timestamps.Count > 0 ? (currentVideo.timestamps[1] - currentVideo.timestamps[0]) / gameDuration : 0.25f
        };
        pointTimeFraction.Add(1 - pointTimeFraction[2] - pointTimeFraction[1] - pointTimeFraction[0]);
    }

    public override void startGame(InputAction.CallbackContext context)
    {
        if (pointToPlayer[currentPoint] == 0) { return; }

        base.startGame(context);
        videoPlayer.Play();
    }

    public override void answer(InputAction.CallbackContext context)
    {
        base.answer(context);
        if (!answerState)
        {
            videoPlayer.Play();
            showAnswerButton.gameObject.SetActive(false);
        }
        else
        {
            videoPlayer.Pause();
            showAnswerButton.gameObject.SetActive(true);
            nextButton.gameObject.SetActive(false);
        }
    }

    #region Answer
    public void showAnswer()
    {
        videoImage.gameObject.SetActive(false);
        answerImage.gameObject.SetActive(true);

        fitAnswerImageSize();

        nextButton.gameObject.SetActive(true);
        nextAction.action.started -= next;
        showAnswerButton.gameObject.SetActive(false);
    }

    public void fitAnswerImageSize()
    {
        if (answerImage.sprite != null)
        {
            float spriteAspectRatio = (float)answerImage.sprite.rect.width / answerImage.sprite.rect.height;
            float baseAspectRatio = answerImageBaseSize.x / answerImageBaseSize.y;
            Vector2 fittedSize;

            if (spriteAspectRatio > baseAspectRatio)
            {
                // Le sprite est relativement plus large que la zone disponible.
                fittedSize = new Vector2(answerImageBaseSize.x, answerImageBaseSize.x / spriteAspectRatio);
            }
            else
            {
                // Le sprite est relativement plus haut que la zone disponible.
                fittedSize = new Vector2(answerImageBaseSize.y * spriteAspectRatio, answerImageBaseSize.y);
            }

            answerImage.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, fittedSize.x);
            answerImage.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, fittedSize.y);

            answerImage.preserveAspect = true;
        }
    }

    public override void next()
    {
        currentVideoIndex++;
        if (currentVideoIndex >= videos.Count) { showFinalImage(); }
        else { resetGame(); }
    }
    public void next(InputAction.CallbackContext context) { next(); }

    #endregion Answer

    public virtual void showFinalImage()
    {
        answerImage.sprite = finalImage;
        fitAnswerImageSize();

        returnMenuButton.gameObject.SetActive(true);
    }

}
