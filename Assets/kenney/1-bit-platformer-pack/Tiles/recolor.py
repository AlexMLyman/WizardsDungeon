import os
from PIL import Image

def batch_recolor_sprites(input_folder, output_folder, target_color):
    """
    Scans a folder for PNGs, replaces pure white pixels with a target color,
    and preserves original transparency.
    """
    # Create the output folder if it doesn't exist
    if not os.path.exists(output_folder):
        os.makedirs(output_folder)
        print(f"Created output folder: {output_folder}")

    # Loop through all files in the input folder
    for filename in os.listdir(input_folder):
        if filename.lower().endswith(".png"):
            input_path = os.path.join(input_folder, filename)
            output_path = os.path.join(output_folder, filename)

            # Open image and ensure it's in RGBA mode (Red, Green, Blue, Alpha)
            img = Image.open(input_path).convert("RGBA")
            pixel_data = img.getdata()

            new_pixels = []
            for pixel in pixel_data:
                # pixel is a tuple: (R, G, B, A)
                r, g, b, a = pixel
                
                # Check if the pixel is pure white
                if r == 255 and g == 255 and b == 255:
                    # Replace RGB with our target color, but keep the original Alpha (transparency)
                    new_pixels.append((target_color[0], target_color[1], target_color[2], a))
                else:
                    # Keep the pixel exactly as it was
                    new_pixels.append(pixel)

            # Apply the new pixels to the image and save
            img.putdata(new_pixels)
            img.save(output_path, "PNG")
            print(f"Processed: {filename}")

    print("Batch recolor complete!")

# --- Configuration ---
# Folder containing your original sprites
INPUT_DIR = "./default/" 

# Folder where the recolored sprites will be saved
OUTPUT_DIR = "./default_recolored/" 

# The off-white color you want to use (R, G, B format)
# E.g., (245, 245, 240) is a warm off-white (ivory/bone)
OFF_WHITE = (206, 198, 184)
# Run the script
batch_recolor_sprites(INPUT_DIR, OUTPUT_DIR, OFF_WHITE)